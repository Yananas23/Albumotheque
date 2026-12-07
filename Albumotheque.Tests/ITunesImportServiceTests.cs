using Albumotheque.ApiService.Services;
using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.Tests;

public sealed class ITunesImportServiceTests
{
    [Fact]
    public async Task Import_persists_Apple_id_store_link_and_tracks_without_duplicates()
    {
        await using var dbContext = await CreateDbContextAsync();
        var service = new ITunesImportService(dbContext, new StubITunesClient(CreateAlbum()));
        var initialAlbumCount = await dbContext.Albums.CountAsync();
        var request = new ImportITunesAlbumRequest { CollectionId = 987654321 };

        var first = await service.ImportAlbumAsync(request, CancellationToken.None);
        var duplicate = await service.ImportAlbumAsync(request, CancellationToken.None);

        Assert.NotNull(first);
        Assert.False(first.AlreadyPresent);
        Assert.NotNull(duplicate);
        Assert.True(duplicate.AlreadyPresent);
        Assert.Equal(first.AlbumId, duplicate.AlbumId);
        Assert.Equal(initialAlbumCount + 1, await dbContext.Albums.CountAsync());

        var album = await dbContext.Albums
            .Include(candidate => candidate.Artist)
            .Include(candidate => candidate.Genre)
            .Include(candidate => candidate.Tracks)
            .SingleAsync(candidate => candidate.AppleCollectionId == 987654321);
        Assert.Equal("Lumières", album.Title);
        Assert.Equal("Nora", album.Artist.Name);
        Assert.Equal("Pop", album.Genre.Name);
        Assert.Equal("https://music.apple.com/fr/album/lumieres/987654321", album.AppleStoreUrl);
        Assert.Equal(2, album.Tracks.Count);
    }

    [Fact]
    public async Task Importing_iTunes_album_can_accept_a_pending_suggestion_once()
    {
        await using var dbContext = await CreateDbContextAsync();
        var suggestion = new AlbumSuggestion
        {
            Id = Guid.NewGuid(),
            UserId = "member-1",
            Title = "Titre proposé",
            ArtistName = "Artiste proposé",
            ReleaseDate = new DateOnly(2020, 1, 1),
            CoverUrl = "/images/covers/album-cover.svg",
            CreatedAt = DateTimeOffset.UtcNow
        };
        dbContext.AlbumSuggestions.Add(suggestion);
        await dbContext.SaveChangesAsync();
        var service = new ITunesImportService(dbContext, new StubITunesClient(CreateAlbum()));
        var request = new ImportITunesAlbumRequest
        {
            CollectionId = 987654321,
            Title = "Titre corrigé",
            ArtistName = "Artiste corrigé",
            GenreName = "Jazz"
        };

        var result = await service.ImportSuggestionAsync(
            suggestion.Id,
            request,
            CancellationToken.None);
        var repeated = await service.ImportSuggestionAsync(
            suggestion.Id,
            request,
            CancellationToken.None);

        Assert.Equal(ITunesSuggestionImportStatus.Imported, result.Status);
        Assert.Equal(ITunesSuggestionImportStatus.AlreadyProcessed, repeated.Status);
        Assert.Equal(AlbumSuggestionStatus.Accepted, suggestion.Status);
        Assert.NotNull(suggestion.ReviewedAt);
        var imported = await dbContext.Albums
            .SingleAsync(album => album.AppleCollectionId == 987654321);
        Assert.Equal("Titre corrigé", imported.Title);
        Assert.Equal(new DateOnly(2020, 1, 1), imported.ReleaseDate);
    }

    private static ITunesAlbumDto CreateAlbum() =>
        new(
            987654321,
            12345,
            "Lumières",
            "Nora",
            new DateOnly(2022, 4, 15),
            "Pop",
            "https://is1-ssl.mzstatic.com/image/thumb/Music/cover.jpg",
            true,
            "https://music.apple.com/fr/album/lumieres/987654321",
            2,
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

    private sealed class StubITunesClient(ITunesAlbumDto album) : IITunesMusicClient
    {
        public Task<IReadOnlyList<ITunesAlbumDto>> SearchAlbumsAsync(
            string? title,
            string? artist,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ITunesAlbumDto>>([album]);

        public Task<ITunesAlbumDto?> GetAlbumAsync(
            long collectionId,
            CancellationToken cancellationToken) =>
            Task.FromResult<ITunesAlbumDto?>(collectionId == album.CollectionId ? album : null);
    }
}
