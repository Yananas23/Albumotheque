using Albumotheque.ApiService.Services;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.Tests;

public sealed class CommentServiceTests
{
    [Fact]
    public async Task Comments_are_scoped_to_the_owner_and_admin_can_delete_them()
    {
        await using var dbContext = await CreateDbContextAsync();
        var service = new CommentService(dbContext);
        var albumId = Guid.Parse("30000000-0000-0000-0000-000000000001");

        var created = await service.AddCommentAsync(
            "user-a",
            "Membre A",
            albumId,
            "Très bel album.",
            CancellationToken.None);

        Assert.NotNull(created);
        Assert.Equal("Membre A", created.AuthorName);
        Assert.Equal(created.CreatedAt, created.UpdatedAt);

        var userAComments = await service.GetProfileCommentsAsync("user-a", CancellationToken.None);
        var userBComments = await service.GetProfileCommentsAsync("user-b", CancellationToken.None);
        Assert.Single(userAComments);
        Assert.Equal("Les villes endormies", userAComments[0].AlbumTitle);
        Assert.Empty(userBComments);

        Assert.Null(await service.UpdateCommentAsync(
            "user-b",
            created.Id,
            "Modification non autorisée.",
            CancellationToken.None));

        var updated = await service.UpdateCommentAsync(
            "user-a",
            created.Id,
            "Version corrigée.",
            CancellationToken.None);
        Assert.Equal("Version corrigée.", updated?.Content);
        Assert.True(updated?.UpdatedAt > created.CreatedAt);

        Assert.False(await service.DeleteCommentAsync(
            "user-b",
            created.Id,
            false,
            CancellationToken.None));
        Assert.True(await service.DeleteCommentAsync(
            "admin",
            created.Id,
            true,
            CancellationToken.None));
        Assert.Empty(await service.GetAlbumCommentsAsync(albumId, CancellationToken.None) ?? []);
    }

    [Fact]
    public async Task Adding_a_comment_for_a_missing_album_returns_no_comment()
    {
        await using var dbContext = await CreateDbContextAsync();
        var service = new CommentService(dbContext);

        var result = await service.AddCommentAsync(
            "user-a",
            "Membre A",
            Guid.NewGuid(),
            "Commentaire.",
            CancellationToken.None);

        Assert.Null(result);
        Assert.Empty(await dbContext.Comments.ToListAsync());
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
