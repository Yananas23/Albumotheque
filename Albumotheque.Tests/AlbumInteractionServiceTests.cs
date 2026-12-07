using Albumotheque.ApiService.Services;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.Tests;

public sealed class AlbumInteractionServiceTests
{
    [Fact]
    public async Task Favorites_are_unique_and_scoped_to_the_keycloak_subject()
    {
        await using var dbContext = await CreateDbContextAsync();
        var service = new AlbumInteractionService(dbContext);
        var albumId = Guid.Parse("30000000-0000-0000-0000-000000000001");

        var added = await service.AddFavoriteAsync("user-a", albumId, CancellationToken.None);
        var duplicate = await service.AddFavoriteAsync("user-a", albumId, CancellationToken.None);
        var userAFavorites = await service.GetFavoritesAsync("user-a", CancellationToken.None);
        var userBFavorites = await service.GetFavoritesAsync("user-b", CancellationToken.None);

        Assert.True(added.Created);
        Assert.NotNull(added.Favorite);
        Assert.False(duplicate.Created);
        Assert.Equal(added.Favorite, duplicate.Favorite);
        Assert.Single(userAFavorites);
        Assert.Empty(userBFavorites);

        Assert.True(await service.RemoveFavoriteAsync("user-a", albumId, CancellationToken.None));
        Assert.Empty(await service.GetFavoritesAsync("user-a", CancellationToken.None));
        Assert.False(await service.RemoveFavoriteAsync("user-a", albumId, CancellationToken.None));
    }

    [Fact]
    public async Task Rating_is_updated_for_the_same_user_and_aggregated_across_users()
    {
        await using var dbContext = await CreateDbContextAsync();
        var service = new AlbumInteractionService(dbContext);
        var albumId = Guid.Parse("30000000-0000-0000-0000-000000000001");

        var firstRating = await service.SaveRatingAsync("user-a", albumId, 3, CancellationToken.None);
        var updatedRating = await service.SaveRatingAsync("user-a", albumId, 5, CancellationToken.None);
        var otherUserRating = await service.SaveRatingAsync("user-b", albumId, 4, CancellationToken.None);
        var currentRating = await service.GetMyRatingAsync("user-a", albumId, CancellationToken.None);
        var profileRatings = await service.GetProfileRatingsAsync("user-a", CancellationToken.None);
        var summary = await service.GetRatingSummaryAsync(albumId, CancellationToken.None);

        Assert.NotNull(firstRating);
        Assert.True(firstRating.Created);
        Assert.NotNull(updatedRating);
        Assert.False(updatedRating.Created);
        Assert.Equal(firstRating.Rating.CreatedAt, updatedRating.Rating.CreatedAt);
        Assert.Equal(5, currentRating?.Value);
        Assert.Single(profileRatings);
        Assert.Equal("Les villes endormies", profileRatings[0].AlbumTitle);
        Assert.Equal(5, profileRatings[0].Value);
        Assert.NotNull(otherUserRating);
        Assert.NotNull(summary);
        Assert.Equal(2, summary.RatingCount);
        Assert.Equal(4.5, summary.AverageRating!.Value, precision: 1);
        Assert.Equal(2, await dbContext.Ratings.CountAsync());
    }

    [Fact]
    public async Task Rating_rejects_values_outside_the_supported_range()
    {
        await using var dbContext = await CreateDbContextAsync();
        var service = new AlbumInteractionService(dbContext);
        var albumId = Guid.Parse("30000000-0000-0000-0000-000000000001");

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.SaveRatingAsync("user-a", albumId, 6, CancellationToken.None));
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
