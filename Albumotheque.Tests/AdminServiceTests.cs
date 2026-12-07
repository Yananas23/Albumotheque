using Albumotheque.ApiService.Services;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.Tests;

public sealed class AdminServiceTests
{
    [Fact]
    public async Task Accepting_suggestion_creates_related_catalog_records_and_is_one_time_only()
    {
        await using var dbContext = await CreateDbContextAsync();
        var suggestion = new AlbumSuggestion
        {
            Id = Guid.NewGuid(),
            UserId = "member-1",
            Title = "Nuit claire",
            ArtistName = "Aurore",
            ReleaseDate = new DateOnly(2024, 5, 10),
            GenreName = "Indie",
            CoverUrl = "https://example.test/cover.jpg",
            CreatedAt = DateTimeOffset.UtcNow
        };
        dbContext.AlbumSuggestions.Add(suggestion);
        await dbContext.SaveChangesAsync();
        var service = new AdminService(dbContext);

        var result = await service.ReviewSuggestionAsync(
            suggestion.Id,
            accept: true,
            reason: null,
            CancellationToken.None);
        var processedAgain = await service.ReviewSuggestionAsync(
            suggestion.Id,
            accept: false,
            reason: "Non.",
            CancellationToken.None);

        Assert.Equal(SuggestionReviewResult.Accepted, result);
        Assert.Equal(SuggestionReviewResult.AlreadyProcessed, processedAgain);
        Assert.Equal(AlbumSuggestionStatus.Accepted, suggestion.Status);
        Assert.NotNull(suggestion.ReviewedAt);
        Assert.Null(suggestion.AdminComment);
        Assert.True(await dbContext.Artists.AnyAsync(artist => artist.Name == "Aurore"));
        Assert.True(await dbContext.Genres.AnyAsync(genre => genre.Name == "Indie"));
        Assert.True(await dbContext.Albums.AnyAsync(album =>
            album.Title == "Nuit claire" && album.Artist.Name == "Aurore"));
    }

    [Fact]
    public async Task Accepting_existing_album_does_not_create_a_duplicate()
    {
        await using var dbContext = await CreateDbContextAsync();
        var suggestion = new AlbumSuggestion
        {
            Id = Guid.NewGuid(),
            UserId = "member-1",
            Title = "Les villes endormies",
            ArtistName = "Les Heures Claires",
            ReleaseDate = new DateOnly(2026, 10, 14),
            GenreName = "Indie pop",
            CoverUrl = "https://example.test/duplicate.jpg",
            CreatedAt = DateTimeOffset.UtcNow
        };
        dbContext.AlbumSuggestions.Add(suggestion);
        await dbContext.SaveChangesAsync();
        var service = new AdminService(dbContext);
        var initialAlbumCount = await dbContext.Albums.CountAsync();

        var result = await service.ReviewSuggestionAsync(
            suggestion.Id,
            accept: true,
            reason: null,
            CancellationToken.None);

        Assert.Equal(SuggestionReviewResult.Accepted, result);
        Assert.Equal(initialAlbumCount, await dbContext.Albums.CountAsync());
        Assert.Equal(AlbumSuggestionStatus.Accepted, suggestion.Status);
    }

    [Fact]
    public async Task Rejecting_suggestion_records_reason_and_review_time()
    {
        await using var dbContext = await CreateDbContextAsync();
        var suggestion = new AlbumSuggestion
        {
            Id = Guid.NewGuid(),
            UserId = "member-1",
            Title = "Album refusé",
            ArtistName = "Artiste",
            ReleaseDate = new DateOnly(2024, 1, 1),
            CoverUrl = "https://example.test/cover.jpg",
            CreatedAt = DateTimeOffset.UtcNow
        };
        dbContext.AlbumSuggestions.Add(suggestion);
        await dbContext.SaveChangesAsync();
        var service = new AdminService(dbContext);

        var result = await service.ReviewSuggestionAsync(
            suggestion.Id,
            accept: false,
            "  Déjà présent dans le catalogue.  ",
            CancellationToken.None);

        Assert.Equal(SuggestionReviewResult.Rejected, result);
        Assert.Equal(AlbumSuggestionStatus.Rejected, suggestion.Status);
        Assert.Equal("Déjà présent dans le catalogue.", suggestion.AdminComment);
        Assert.NotNull(suggestion.ReviewedAt);
        Assert.Empty(await dbContext.Albums
            .Where(album => album.Title == "Album refusé")
            .ToListAsync());
    }

    [Fact]
    public async Task Featured_album_selection_is_unique_and_limited_to_five()
    {
        await using var dbContext = await CreateDbContextAsync();
        var service = new AdminService(dbContext);

        var firstAdd = await service.AddFeaturedAlbumAsync(
            Guid.Parse("30000000-0000-0000-0000-000000000004"),
            CancellationToken.None);
        var duplicate = await service.AddFeaturedAlbumAsync(
            Guid.Parse("30000000-0000-0000-0000-000000000004"),
            CancellationToken.None);
        var fifth = await service.AddFeaturedAlbumAsync(
            Guid.Parse("30000000-0000-0000-0000-000000000007"),
            CancellationToken.None);
        var overLimit = await service.AddFeaturedAlbumAsync(
            Guid.Parse("30000000-0000-0000-0000-000000000008"),
            CancellationToken.None);

        Assert.Equal(FeaturedAlbumAddStatus.Added, firstAdd.Status);
        Assert.Equal(4, firstAdd.FeaturedAlbum?.Position);
        Assert.Equal(FeaturedAlbumAddStatus.AlreadyFeatured, duplicate.Status);
        Assert.Equal(FeaturedAlbumAddStatus.Added, fifth.Status);
        Assert.Equal(5, fifth.FeaturedAlbum?.Position);
        Assert.Equal(FeaturedAlbumAddStatus.LimitReached, overLimit.Status);
        Assert.Equal(5, (await service.GetFeaturedAlbumsAsync(CancellationToken.None)).Count);

        Assert.True(await service.RemoveFeaturedAlbumAsync(
            Guid.Parse("30000000-0000-0000-0000-000000000004"),
            CancellationToken.None));
        Assert.False(await service.RemoveFeaturedAlbumAsync(
            Guid.Parse("30000000-0000-0000-0000-000000000004"),
            CancellationToken.None));
    }

    [Fact]
    public async Task Admin_album_search_matches_genre_and_featured_order_can_be_rearranged()
    {
        await using var dbContext = await CreateDbContextAsync();
        var service = new AdminService(dbContext);

        var search = await service.SearchAlbumsAsync(
            "Indie",
            1,
            10,
            CancellationToken.None);
        Assert.NotEmpty(search.Items);
        Assert.All(search.Items, album => Assert.Equal("Indie pop", album.GenreName));

        var initial = await service.GetFeaturedAlbumsAsync(CancellationToken.None);
        var reversedIds = initial.Reverse().Select(album => album.AlbumId).ToArray();
        Assert.True(await service.ReorderFeaturedAlbumsAsync(reversedIds, CancellationToken.None));

        var reordered = await service.GetFeaturedAlbumsAsync(CancellationToken.None);
        Assert.Equal(reversedIds, reordered.Select(album => album.AlbumId));
        Assert.Equal(Enumerable.Range(1, initial.Count), reordered.Select(album => album.Position));
        Assert.False(await service.ReorderFeaturedAlbumsAsync(
            [reversedIds[0], reversedIds[0]],
            CancellationToken.None));
    }

    private static async Task<AlbumothequeDbContext> CreateDbContextAsync()
    {
        var options = new DbContextOptionsBuilder<AlbumothequeDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var dbContext = new AlbumothequeDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();
        return dbContext;
    }
}
