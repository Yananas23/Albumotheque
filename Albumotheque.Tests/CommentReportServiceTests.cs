using Albumotheque.ApiService.Services;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.Tests;

public sealed class CommentReportServiceTests
{
    [Fact]
    public async Task Reports_are_unique_per_user_grouped_by_comment_and_dismissed_together()
    {
        await using var dbContext = await CreateDbContextAsync();
        var comment = await CreateCommentAsync(dbContext);
        var service = new CommentReportService(dbContext);

        var ownReport = await service.CreateAsync(
            comment.Id,
            "comment-owner",
            CommentReportReasons.Other,
            null,
            CancellationToken.None);
        var firstReport = await service.CreateAsync(
            comment.Id,
            "reporter-a",
            CommentReportReasons.Spam,
            "Publicité répétée.",
            CancellationToken.None);
        var secondReport = await service.CreateAsync(
            comment.Id,
            "reporter-b",
            CommentReportReasons.InappropriateContent,
            null,
            CancellationToken.None);
        var duplicate = await service.CreateAsync(
            comment.Id,
            "reporter-a",
            CommentReportReasons.Other,
            null,
            CancellationToken.None);

        Assert.Equal(CreateCommentReportStatus.OwnComment, ownReport.Status);
        Assert.Equal(CreateCommentReportStatus.Created, firstReport.Status);
        Assert.Equal(CreateCommentReportStatus.Created, secondReport.Status);
        Assert.Equal(CreateCommentReportStatus.AlreadyReported, duplicate.Status);

        var queue = await service.GetPendingQueueAsync(1, 25, CancellationToken.None);
        var queueItem = Assert.Single(queue.Items);
        Assert.Equal(comment.Id, queueItem.CommentId);
        Assert.Equal(2, queueItem.ReportCount);
        Assert.Equal(2, queueItem.Reports.Count);

        Assert.Equal(
            ReviewCommentReportsStatus.Reviewed,
            await service.ReviewAsync(comment.Id, "admin-1", false, CancellationToken.None));
        Assert.False(comment.IsDeleted);
        Assert.Empty((await service.GetPendingQueueAsync(1, 25, CancellationToken.None)).Items);
        Assert.All(await dbContext.CommentReports.ToListAsync(), report =>
        {
            Assert.Equal(CommentReportStatus.Dismissed, report.Status);
            Assert.Equal("admin-1", report.ReviewedBy);
            Assert.NotNull(report.ReviewedAt);
        });
    }

    [Fact]
    public async Task Deleting_reported_comment_hides_it_but_preserves_report_history()
    {
        await using var dbContext = await CreateDbContextAsync();
        var comment = await CreateCommentAsync(dbContext);
        var service = new CommentReportService(dbContext);
        var report = await service.CreateAsync(
            comment.Id,
            "reporter-a",
            CommentReportReasons.Harassment,
            "Attaque personnelle.",
            CancellationToken.None);

        Assert.Equal(CreateCommentReportStatus.Created, report.Status);
        Assert.Equal(
            ReviewCommentReportsStatus.Reviewed,
            await service.ReviewAsync(comment.Id, "admin-2", true, CancellationToken.None));

        Assert.True(comment.IsDeleted);
        Assert.Empty(await new CommentService(dbContext)
            .GetAlbumCommentsAsync(comment.AlbumId, CancellationToken.None) ?? []);
        var storedReport = await dbContext.CommentReports.SingleAsync();
        Assert.Equal(CommentReportStatus.ActionTaken, storedReport.Status);
        Assert.Equal("admin-2", storedReport.ReviewedBy);
        Assert.NotNull(storedReport.ReviewedAt);
        Assert.Equal(comment.Id, storedReport.CommentId);
        Assert.Empty((await service.GetPendingQueueAsync(1, 25, CancellationToken.None)).Items);
    }

    private static async Task<Comment> CreateCommentAsync(AlbumothequeDbContext dbContext)
    {
        var comment = new Comment
        {
            Id = Guid.NewGuid(),
            UserId = "comment-owner",
            AlbumId = Guid.Parse("30000000-0000-0000-0000-000000000001"),
            AuthorName = "Membre",
            Content = "Commentaire à examiner.",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        dbContext.Comments.Add(comment);
        await dbContext.SaveChangesAsync();
        return comment;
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
