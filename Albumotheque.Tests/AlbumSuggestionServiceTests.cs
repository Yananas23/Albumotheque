using Albumotheque.ApiService.Services;
using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.Tests;

public sealed class AlbumSuggestionServiceTests
{
    [Fact]
    public async Task Suggestions_are_created_as_pending_and_visible_only_to_their_owner()
    {
        await using var dbContext = await CreateDbContextAsync();
        var service = new AlbumSuggestionService(dbContext);
        var request = new CreateAlbumSuggestionRequest
        {
            Title = "  Nuit claire  ",
            ArtistName = "  Aurore  ",
            ReleaseDate = new DateOnly(2024, 5, 10),
            GenreName = "  Indie  ",
            CoverUrl = " https://example.test/cover.jpg ",
            Description = "  Une proposition.  "
        };

        var created = await service.CreateAsync("user-a", request, CancellationToken.None);
        var userASuggestions = await service.GetMineAsync("user-a", CancellationToken.None);
        var userBSuggestions = await service.GetMineAsync("user-b", CancellationToken.None);

        Assert.Equal("Nuit claire", created.Title);
        Assert.Equal("Aurore", created.ArtistName);
        Assert.Equal("Indie", created.GenreName);
        Assert.Equal("Pending", created.Status);
        Assert.Equal(AlbumSuggestionStatus.Pending, (await dbContext.AlbumSuggestions.SingleAsync()).Status);
        Assert.Single(userASuggestions);
        Assert.Empty(userBSuggestions);
        Assert.Equal(created.Id, userASuggestions[0].Id);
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
