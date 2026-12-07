using Albumotheque.ApiService.Services;
using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.Tests;

public sealed class MusicBrainzImportServiceTests
{
    private static readonly Guid ReleaseId =
        Guid.Parse("8f2f48fa-89cf-4d10-b62d-f7dc215de145");
    private static readonly Guid ArtistId =
        Guid.Parse("ae1b1a6c-3a5b-4c33-9d8c-332caa05dc31");

    [Fact]
    public async Task Import_persists_release_artist_genre_tracks_and_is_idempotent()
    {
        await using var dbContext = await CreateDbContextAsync();
        var service = new MusicBrainzImportService(dbContext, new StubMusicBrainzClient(CreateRelease()));
        var initialAlbumCount = await dbContext.Albums.CountAsync();
        var initialArtistCount = await dbContext.Artists.CountAsync();
        var request = new ImportMusicBrainzReleaseRequest
        {
            MusicBrainzId = ReleaseId,
            GenreName = "Indie",
            Description = "Une collection de chansons."
        };

        var imported = await service.ImportReleaseAsync(request, CancellationToken.None);
        var duplicate = await service.ImportReleaseAsync(request, CancellationToken.None);

        Assert.NotNull(imported);
        Assert.False(imported.AlreadyPresent);
        Assert.NotNull(duplicate);
        Assert.True(duplicate.AlreadyPresent);
        Assert.Equal(imported.AlbumId, duplicate.AlbumId);
        Assert.Equal(initialAlbumCount + 1, await dbContext.Albums.CountAsync());
        Assert.Equal(initialArtistCount + 1, await dbContext.Artists.CountAsync());
        Assert.Equal(1, await dbContext.Genres.CountAsync(genre => genre.Name == "Indie"));
        var album = await dbContext.Albums
            .Include(candidate => candidate.Artist)
            .Include(candidate => candidate.Tracks)
            .SingleAsync(candidate => candidate.MusicBrainzId == ReleaseId);
        Assert.Equal(ReleaseId, album.MusicBrainzId);
        Assert.Equal(ArtistId, album.Artist.MusicBrainzId);
        Assert.Equal(2, album.Tracks.Count);
        Assert.Equal("Ouverture", album.Tracks.Single(track => track.Position == 1).Title);
    }

    [Fact]
    public async Task Import_for_suggestion_adds_album_and_accepts_suggestion_atomically()
    {
        await using var dbContext = await CreateDbContextAsync();
        var suggestion = new AlbumSuggestion
        {
            Id = Guid.NewGuid(),
            UserId = "member-1",
            Title = "Titre proposé",
            ArtistName = "Artiste proposé",
            ReleaseDate = new DateOnly(2021, 6, 15),
            GenreName = "Rock",
            CoverUrl = "/images/covers/album-cover.svg",
            CreatedAt = DateTimeOffset.UtcNow
        };
        dbContext.AlbumSuggestions.Add(suggestion);
        await dbContext.SaveChangesAsync();
        var service = new MusicBrainzImportService(dbContext, new StubMusicBrainzClient(CreateRelease()));

        var importRequest = new ImportMusicBrainzReleaseRequest
        {
            MusicBrainzId = ReleaseId,
            Title = "Titre corrigé",
            ArtistName = "Artiste corrigé",
            ReleaseDate = new DateOnly(2021, 7, 1),
            GenreName = "Jazz",
            CoverUrl = "https://coverartarchive.org/release/example/front-250"
        };
        var result = await service.ImportSuggestionAsync(
            suggestion.Id,
            importRequest,
            CancellationToken.None);
        var repeated = await service.ImportSuggestionAsync(
            suggestion.Id,
            importRequest,
            CancellationToken.None);

        Assert.Equal(MusicBrainzSuggestionImportStatus.Imported, result.Status);
        Assert.Equal(MusicBrainzSuggestionImportStatus.AlreadyProcessed, repeated.Status);
        Assert.NotNull(result.ImportResult);
        Assert.Equal("Titre corrigé", result.ImportResult.Title);
        Assert.Equal(AlbumSuggestionStatus.Accepted, suggestion.Status);
        Assert.NotNull(suggestion.ReviewedAt);
        var album = await dbContext.Albums.SingleAsync(candidate => candidate.MusicBrainzId == ReleaseId);
        Assert.Equal("Titre corrigé", album.Title);
        Assert.Equal(new DateOnly(2021, 7, 1), album.ReleaseDate);
        Assert.Equal("https://coverartarchive.org/release/example/front-250", album.CoverUrl);
        Assert.Equal(
            "Jazz",
            await dbContext.Genres.Where(genre => genre.Name == "Jazz")
                .Select(genre => genre.Name)
                .SingleAsync());
    }

    [Fact]
    public async Task Import_requires_a_release_date_when_musicbrainz_has_none()
    {
        await using var dbContext = await CreateDbContextAsync();
        var initialAlbumCount = await dbContext.Albums.CountAsync();
        var release = CreateRelease() with { ReleaseDate = null };
        var service = new MusicBrainzImportService(dbContext, new StubMusicBrainzClient(release));

        await Assert.ThrowsAsync<MusicBrainzImportValidationException>(() =>
            service.ImportReleaseAsync(
                new ImportMusicBrainzReleaseRequest { MusicBrainzId = ReleaseId },
                CancellationToken.None));

        Assert.Equal(initialAlbumCount, await dbContext.Albums.CountAsync());
    }

    private static MusicBrainzReleaseDto CreateRelease() =>
        new(
            ReleaseId,
            ArtistId,
            "Les saisons",
            "Les Passagers",
            new DateOnly(2020, 1, 1),
            "https://coverartarchive.org/release/8f2f48fa-89cf-4d10-b62d-f7dc215de145/front-250",
            true,
            false,
            [
                new AlbumTrackDto(1, 1, "Ouverture", 180000),
                new AlbumTrackDto(1, 2, "Retour", null)
            ]);

    private static async Task<AlbumothequeDbContext> CreateDbContextAsync()
    {
        var options = new DbContextOptionsBuilder<AlbumothequeDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var dbContext = new AlbumothequeDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();
        return dbContext;
    }

    private sealed class StubMusicBrainzClient(MusicBrainzReleaseDto release) : IMusicBrainzClient
    {
        public Task<IReadOnlyList<MusicBrainzReleaseDto>> SearchReleasesAsync(
            string title,
            string? artist,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<MusicBrainzReleaseDto>>([release]);

        public Task<MusicBrainzReleaseDto?> GetReleaseAsync(
            Guid musicBrainzId,
            CancellationToken cancellationToken) =>
            Task.FromResult<MusicBrainzReleaseDto?>(musicBrainzId == release.MusicBrainzId ? release : null);
    }
}
