using System.Data;
using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Albumotheque.ApiService.Services;

public interface IMusicBrainzImportService
{
    Task<IReadOnlyList<MusicBrainzReleaseDto>> SearchReleasesAsync(
        string title,
        string? artist,
        CancellationToken cancellationToken);

    Task<MusicBrainzReleaseDto?> GetReleaseAsync(
        Guid musicBrainzId,
        CancellationToken cancellationToken);

    Task<MusicBrainzImportResultDto?> ImportReleaseAsync(
        ImportMusicBrainzReleaseRequest request,
        CancellationToken cancellationToken);

    Task<MusicBrainzSuggestionImportResult> ImportSuggestionAsync(
        Guid suggestionId,
        ImportMusicBrainzReleaseRequest request,
        CancellationToken cancellationToken);
}

public enum MusicBrainzSuggestionImportStatus
{
    Imported,
    SuggestionNotFound,
    AlreadyProcessed,
    ReleaseNotFound
}

public sealed record MusicBrainzSuggestionImportResult(
    MusicBrainzSuggestionImportStatus Status,
    MusicBrainzImportResultDto? ImportResult);

public sealed class MusicBrainzImportService(
    AlbumothequeDbContext dbContext,
    IMusicBrainzClient musicBrainzClient) : IMusicBrainzImportService
{
    public async Task<IReadOnlyList<MusicBrainzReleaseDto>> SearchReleasesAsync(
        string title,
        string? artist,
        CancellationToken cancellationToken)
    {
        var releases = await musicBrainzClient.SearchReleasesAsync(
            title,
            artist,
            cancellationToken);
        var releaseIds = releases.Select(release => release.MusicBrainzId).ToArray();
        var importedIds = await dbContext.Albums
            .AsNoTracking()
            .Where(album => album.MusicBrainzId.HasValue
                && releaseIds.Contains(album.MusicBrainzId.Value))
            .Select(album => album.MusicBrainzId!.Value)
            .ToHashSetAsync(cancellationToken);

        return releases
            .Select(release => release with
            {
                AlreadyImported = importedIds.Contains(release.MusicBrainzId)
            })
            .ToArray();
    }

    public async Task<MusicBrainzReleaseDto?> GetReleaseAsync(
        Guid musicBrainzId,
        CancellationToken cancellationToken)
    {
        var release = await musicBrainzClient.GetReleaseAsync(musicBrainzId, cancellationToken);
        if (release is null)
        {
            return null;
        }

        var alreadyImported = await dbContext.Albums
            .AsNoTracking()
            .AnyAsync(album => album.MusicBrainzId == musicBrainzId, cancellationToken);
        return release with { AlreadyImported = alreadyImported };
    }

    public async Task<MusicBrainzImportResultDto?> ImportReleaseAsync(
        ImportMusicBrainzReleaseRequest request,
        CancellationToken cancellationToken)
    {
        var release = await musicBrainzClient.GetReleaseAsync(
            request.MusicBrainzId,
            cancellationToken);
        if (release is null)
        {
            return null;
        }

        await using var transaction = await BeginSerializableTransactionAsync(cancellationToken);
        var result = await PersistReleaseAsync(release, request, cancellationToken);
        await CommitAsync(transaction, cancellationToken);
        return result;
    }

    public async Task<MusicBrainzSuggestionImportResult> ImportSuggestionAsync(
        Guid suggestionId,
        ImportMusicBrainzReleaseRequest request,
        CancellationToken cancellationToken)
    {
        var currentStatus = await dbContext.AlbumSuggestions
            .Where(suggestion => suggestion.Id == suggestionId)
            .Select(suggestion => (AlbumSuggestionStatus?)suggestion.Status)
            .SingleOrDefaultAsync(cancellationToken);
        if (currentStatus is null)
        {
            return new MusicBrainzSuggestionImportResult(
                MusicBrainzSuggestionImportStatus.SuggestionNotFound,
                null);
        }

        if (currentStatus != AlbumSuggestionStatus.Pending)
        {
            return new MusicBrainzSuggestionImportResult(
                MusicBrainzSuggestionImportStatus.AlreadyProcessed,
                null);
        }

        var release = await musicBrainzClient.GetReleaseAsync(
            request.MusicBrainzId,
            cancellationToken);
        if (release is null)
        {
            return new MusicBrainzSuggestionImportResult(
                MusicBrainzSuggestionImportStatus.ReleaseNotFound,
                null);
        }

        await using var transaction = await BeginSerializableTransactionAsync(cancellationToken);
        var suggestion = await dbContext.AlbumSuggestions
            .SingleOrDefaultAsync(candidate => candidate.Id == suggestionId, cancellationToken);
        if (suggestion is null)
        {
            return new MusicBrainzSuggestionImportResult(
                MusicBrainzSuggestionImportStatus.SuggestionNotFound,
                null);
        }

        if (suggestion.Status != AlbumSuggestionStatus.Pending)
        {
            return new MusicBrainzSuggestionImportResult(
                MusicBrainzSuggestionImportStatus.AlreadyProcessed,
                null);
        }

        var correctedRequest = request with
        {
            Title = string.IsNullOrWhiteSpace(request.Title) ? suggestion.Title : request.Title,
            ArtistName = string.IsNullOrWhiteSpace(request.ArtistName)
                ? suggestion.ArtistName
                : request.ArtistName,
            ReleaseDate = request.ReleaseDate ?? suggestion.ReleaseDate,
            GenreName = string.IsNullOrWhiteSpace(request.GenreName)
                ? suggestion.GenreName
                : request.GenreName,
            CoverUrl = string.IsNullOrWhiteSpace(request.CoverUrl)
                ? suggestion.CoverUrl
                : request.CoverUrl,
            Description = string.IsNullOrWhiteSpace(request.Description)
                ? suggestion.Description
                : request.Description
        };

        var importResult = await PersistReleaseAsync(release, correctedRequest, cancellationToken);
        suggestion.Status = AlbumSuggestionStatus.Accepted;
        suggestion.AdminComment = null;
        suggestion.ReviewedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        await CommitAsync(transaction, cancellationToken);
        return new MusicBrainzSuggestionImportResult(
            MusicBrainzSuggestionImportStatus.Imported,
            importResult);
    }

    private async Task<MusicBrainzImportResultDto> PersistReleaseAsync(
        MusicBrainzReleaseDto release,
        ImportMusicBrainzReleaseRequest request,
        CancellationToken cancellationToken)
    {
        var title = FirstNonEmpty(request.Title, release.Title);
        var artistName = FirstNonEmpty(request.ArtistName, release.ArtistName);
        var releaseDate = request.ReleaseDate ?? release.ReleaseDate
            ?? throw new MusicBrainzImportValidationException(
                "La date de sortie est absente ; renseignez-la avant l’import.");

        if (title == "Titre inconnu" || artistName == "Artiste inconnu")
        {
            throw new MusicBrainzImportValidationException(
                "Le titre et l’artiste doivent être renseignés avant l’import.");
        }

        var existing = await dbContext.Albums
            .Include(album => album.Artist)
            .Include(album => album.Tracks)
            .SingleOrDefaultAsync(
                album => album.MusicBrainzId == release.MusicBrainzId,
                cancellationToken);
        existing ??= await dbContext.Albums
            .Include(album => album.Artist)
            .Include(album => album.Tracks)
            .SingleOrDefaultAsync(
                album => album.Title == title && album.Artist.Name == artistName,
                cancellationToken);

        if (existing is not null)
        {
            existing.MusicBrainzId ??= release.MusicBrainzId;
            existing.Artist.MusicBrainzId ??= release.ArtistMusicBrainzId;
            if (existing.Tracks.Count == 0)
            {
                AddTracks(existing, release.Tracks);
            }

            if (existing.CoverUrl == "/images/covers/album-cover.svg"
                && !string.IsNullOrWhiteSpace(request.CoverUrl))
            {
                existing.CoverUrl = request.CoverUrl;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            return new MusicBrainzImportResultDto(
                existing.Id,
                existing.Title,
                existing.Artist.Name,
                AlreadyPresent: true);
        }

        var artist = release.ArtistMusicBrainzId is Guid artistMusicBrainzId
            ? await dbContext.Artists.SingleOrDefaultAsync(
                candidate => candidate.MusicBrainzId == artistMusicBrainzId,
                cancellationToken)
            : null;
        artist ??= await dbContext.Artists
            .SingleOrDefaultAsync(candidate => candidate.Name == artistName, cancellationToken);
        if (artist is null)
        {
            artist = new Artist
            {
                Id = Guid.NewGuid(),
                Name = artistName,
                MusicBrainzId = release.ArtistMusicBrainzId
            };
            dbContext.Artists.Add(artist);
        }
        else
        {
            artist.MusicBrainzId ??= release.ArtistMusicBrainzId;
        }

        var genreName = string.IsNullOrWhiteSpace(request.GenreName)
            ? "Autres"
            : request.GenreName.Trim();
        var genre = await dbContext.Genres
            .SingleOrDefaultAsync(candidate => candidate.Name == genreName, cancellationToken);
        if (genre is null)
        {
            genre = new Genre { Id = Guid.NewGuid(), Name = genreName };
            dbContext.Genres.Add(genre);
        }

        var album = new Album
        {
            Id = Guid.NewGuid(),
            Title = title,
            Artist = artist,
            ReleaseDate = releaseDate,
            CoverUrl = FirstNonEmpty(request.CoverUrl, release.CoverUrl),
            Description = request.Description,
            MusicBrainzId = release.MusicBrainzId,
            Genre = genre,
            CreatedAt = DateTimeOffset.UtcNow
        };
        AddTracks(album, release.Tracks);
        dbContext.Albums.Add(album);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new MusicBrainzImportResultDto(
            album.Id,
            album.Title,
            artist.Name,
            AlreadyPresent: false);
    }

    private static void AddTracks(Album album, IReadOnlyList<AlbumTrackDto> tracks)
    {
        foreach (var track in tracks)
        {
            album.Tracks.Add(new AlbumTrack
            {
                Id = Guid.NewGuid(),
                DiscNumber = track.DiscNumber,
                Position = track.Position,
                Title = track.Title,
                DurationMilliseconds = track.DurationMilliseconds
            });
        }
    }

    private async Task<IDbContextTransaction?> BeginSerializableTransactionAsync(
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsRelational())
        {
            return null;
        }

        return await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
    }

    private static async Task CommitAsync(
        IDbContextTransaction? transaction,
        CancellationToken cancellationToken)
    {
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private static string FirstNonEmpty(string? preferred, string fallback) =>
        string.IsNullOrWhiteSpace(preferred) ? fallback : preferred.Trim();
}

public sealed class MusicBrainzImportValidationException(string message) : Exception(message)
{
}
