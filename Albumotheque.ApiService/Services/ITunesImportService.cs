using System.Data;
using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Albumotheque.ApiService.Services;

public interface IITunesImportService
{
    Task<IReadOnlyList<ITunesAlbumDto>> SearchAlbumsAsync(
        string? title,
        string? artist,
        CancellationToken cancellationToken);

    Task<ITunesAlbumDto?> GetAlbumAsync(long collectionId, CancellationToken cancellationToken);

    Task<ITunesImportResultDto?> ImportAlbumAsync(
        ImportITunesAlbumRequest request,
        CancellationToken cancellationToken);

    Task<ITunesSuggestionImportResult> ImportSuggestionAsync(
        Guid suggestionId,
        ImportITunesAlbumRequest request,
        CancellationToken cancellationToken);
}

public enum ITunesSuggestionImportStatus
{
    Imported,
    SuggestionNotFound,
    AlreadyProcessed,
    AlbumNotFound
}

public sealed record ITunesSuggestionImportResult(
    ITunesSuggestionImportStatus Status,
    ITunesImportResultDto? ImportResult);

public sealed class ITunesImportService(
    AlbumothequeDbContext dbContext,
    IITunesMusicClient iTunesClient) : IITunesImportService
{
    public async Task<IReadOnlyList<ITunesAlbumDto>> SearchAlbumsAsync(
        string? title,
        string? artist,
        CancellationToken cancellationToken)
    {
        var albums = await iTunesClient.SearchAlbumsAsync(title, artist, cancellationToken);
        var collectionIds = albums.Select(album => album.CollectionId).ToArray();
        var importedIds = await dbContext.Albums
            .AsNoTracking()
            .Where(album => album.AppleCollectionId.HasValue
                && collectionIds.Contains(album.AppleCollectionId.Value))
            .Select(album => album.AppleCollectionId!.Value)
            .ToHashSetAsync(cancellationToken);

        return albums.Select(album => album with
        {
            AlreadyImported = importedIds.Contains(album.CollectionId)
        }).ToArray();
    }

    public async Task<ITunesAlbumDto?> GetAlbumAsync(
        long collectionId,
        CancellationToken cancellationToken)
    {
        var album = await iTunesClient.GetAlbumAsync(collectionId, cancellationToken);
        if (album is null)
        {
            return null;
        }

        var alreadyImported = await dbContext.Albums
            .AsNoTracking()
            .AnyAsync(candidate => candidate.AppleCollectionId == collectionId, cancellationToken);
        return album with { AlreadyImported = alreadyImported };
    }

    public async Task<ITunesImportResultDto?> ImportAlbumAsync(
        ImportITunesAlbumRequest request,
        CancellationToken cancellationToken)
    {
        var album = await iTunesClient.GetAlbumAsync(request.CollectionId, cancellationToken);
        if (album is null)
        {
            return null;
        }

        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var result = await PersistAlbumAsync(album, request, cancellationToken);
        await CommitAsync(transaction, cancellationToken);
        return result;
    }

    public async Task<ITunesSuggestionImportResult> ImportSuggestionAsync(
        Guid suggestionId,
        ImportITunesAlbumRequest request,
        CancellationToken cancellationToken)
    {
        var status = await dbContext.AlbumSuggestions
            .Where(suggestion => suggestion.Id == suggestionId)
            .Select(suggestion => (AlbumSuggestionStatus?)suggestion.Status)
            .SingleOrDefaultAsync(cancellationToken);
        if (status is null)
        {
            return new ITunesSuggestionImportResult(
                ITunesSuggestionImportStatus.SuggestionNotFound,
                null);
        }

        if (status != AlbumSuggestionStatus.Pending)
        {
            return new ITunesSuggestionImportResult(
                ITunesSuggestionImportStatus.AlreadyProcessed,
                null);
        }

        var externalAlbum = await iTunesClient.GetAlbumAsync(request.CollectionId, cancellationToken);
        if (externalAlbum is null)
        {
            return new ITunesSuggestionImportResult(
                ITunesSuggestionImportStatus.AlbumNotFound,
                null);
        }

        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var suggestion = await dbContext.AlbumSuggestions
            .SingleOrDefaultAsync(candidate => candidate.Id == suggestionId, cancellationToken);
        if (suggestion is null)
        {
            return new ITunesSuggestionImportResult(
                ITunesSuggestionImportStatus.SuggestionNotFound,
                null);
        }

        if (suggestion.Status != AlbumSuggestionStatus.Pending)
        {
            return new ITunesSuggestionImportResult(
                ITunesSuggestionImportStatus.AlreadyProcessed,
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

        var imported = await PersistAlbumAsync(externalAlbum, correctedRequest, cancellationToken);
        suggestion.Status = AlbumSuggestionStatus.Accepted;
        suggestion.AdminComment = null;
        suggestion.ReviewedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        await CommitAsync(transaction, cancellationToken);
        return new ITunesSuggestionImportResult(ITunesSuggestionImportStatus.Imported, imported);
    }

    private async Task<ITunesImportResultDto> PersistAlbumAsync(
        ITunesAlbumDto externalAlbum,
        ImportITunesAlbumRequest request,
        CancellationToken cancellationToken)
    {
        var title = FirstNonEmpty(request.Title, externalAlbum.Title);
        var artistName = FirstNonEmpty(request.ArtistName, externalAlbum.ArtistName);
        var releaseDate = request.ReleaseDate ?? externalAlbum.ReleaseDate
            ?? throw new ITunesImportValidationException(
                "La date de sortie est absente ; renseignez-la avant l’import.");

        if (externalAlbum.CollectionId <= 0
            || title == "Titre inconnu"
            || artistName == "Artiste inconnu")
        {
            throw new ITunesImportValidationException(
                "L’identifiant, le titre et l’artiste doivent être valides avant l’import.");
        }

        var existing = await dbContext.Albums
            .Include(album => album.Artist)
            .Include(album => album.Tracks)
            .SingleOrDefaultAsync(
                album => album.AppleCollectionId == externalAlbum.CollectionId,
                cancellationToken);
        existing ??= await dbContext.Albums
            .Include(album => album.Artist)
            .Include(album => album.Tracks)
            .SingleOrDefaultAsync(
                album => album.Title == title && album.Artist.Name == artistName,
                cancellationToken);

        if (existing is not null)
        {
            existing.AppleCollectionId ??= externalAlbum.CollectionId;
            existing.AppleStoreUrl ??= externalAlbum.AppleStoreUrl;
            if (existing.Tracks.Count == 0)
            {
                AddTracks(existing, externalAlbum.Tracks);
            }

            if (existing.CoverUrl == "/images/covers/album-cover.svg"
                && request.CoverUrl is not null)
            {
                existing.CoverUrl = request.CoverUrl;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            return new ITunesImportResultDto(existing.Id, existing.Title, existing.Artist.Name, true);
        }

        var artist = await dbContext.Artists
            .SingleOrDefaultAsync(candidate => candidate.Name == artistName, cancellationToken);
        if (artist is null)
        {
            artist = new Artist { Id = Guid.NewGuid(), Name = artistName };
            dbContext.Artists.Add(artist);
        }

        var genreName = FirstNonEmpty(request.GenreName, externalAlbum.GenreName);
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
            CoverUrl = FirstNonEmpty(request.CoverUrl, externalAlbum.CoverUrl),
            Description = request.Description,
            AppleCollectionId = externalAlbum.CollectionId,
            AppleStoreUrl = request.AppleStoreUrl ?? externalAlbum.AppleStoreUrl,
            Genre = genre,
            CreatedAt = DateTimeOffset.UtcNow
        };
        AddTracks(album, externalAlbum.Tracks);
        dbContext.Albums.Add(album);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new ITunesImportResultDto(album.Id, album.Title, artist.Name, false);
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

    private async Task<IDbContextTransaction?> BeginTransactionAsync(CancellationToken cancellationToken) =>
        dbContext.Database.IsRelational()
            ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

    private static async Task CommitAsync(
        IDbContextTransaction? transaction,
        CancellationToken cancellationToken)
    {
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private static string FirstNonEmpty(string? preferred, string? fallback) =>
        string.IsNullOrWhiteSpace(preferred)
            ? string.IsNullOrWhiteSpace(fallback) ? "Autres" : fallback.Trim()
            : preferred.Trim();
}

public sealed class ITunesImportValidationException(string message) : Exception(message);
