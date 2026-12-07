using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.Tests;

public sealed class DemoInteractionSeedDataTests
{
    [Fact]
    public async Task Demo_interactions_are_available_and_seeding_is_idempotent()
    {
        var options = new DbContextOptionsBuilder<AlbumothequeDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var dbContext = new AlbumothequeDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        await DemoInteractionSeedData.SeedAsync(dbContext, CancellationToken.None);
        await DemoInteractionSeedData.SeedAsync(dbContext, CancellationToken.None);

        Assert.Equal(9, await dbContext.Ratings.CountAsync());
        Assert.Equal(5, await dbContext.Comments.CountAsync());
        Assert.Equal(3, await dbContext.AlbumSuggestions
            .CountAsync(suggestion => suggestion.Status == Albumotheque.Core.Entities.AlbumSuggestionStatus.Pending));
    }
}
