using System.Data;
using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Albumotheque.ApiService.Services;

public static class CommentReportReasons
{
    public const string InappropriateContent = "InappropriateContent";
    public const string Harassment = "Harassment";
    public const string Spam = "Spam";
    public const string Discrimination = "Discrimination";
    public const string Other = "Other";

    public static bool IsValid(string reason) =>
        reason is InappropriateContent or Harassment or Spam or Discrimination or Other;
}

public enum CreateCommentReportStatus
{
    Created,
    CommentNotFound,
    OwnComment,
    AlreadyReported
}

public sealed record CommentReportCreationResult(
    CreateCommentReportStatus Status,
    ProfileCommentReportDto? Report);

public enum ReviewCommentReportsStatus
{
    Reviewed,
    NotFound
}

public interface ICommentReportService
{
    Task<CommentReportCreationResult> CreateAsync(
        Guid commentId,
        string reporterUserId,
        string reason,
        string? description,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ProfileCommentReportDto>> GetProfileReportsAsync(
        string userId,
        CancellationToken cancellationToken);

    Task<PagedResultDto<CommentReportQueueItemDto>> GetPendingQueueAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<CommentReportQueueItemDto?> GetPendingCommentReportsAsync(
        Guid commentId,
        CancellationToken cancellationToken);

    Task<ReviewCommentReportsStatus> ReviewAsync(
        Guid commentId,
        string adminUserId,
        bool deleteComment,
        CancellationToken cancellationToken);
}

public sealed class CommentReportService(AlbumothequeDbContext dbContext) : ICommentReportService
{
    public async Task<CommentReportCreationResult> CreateAsync(
        Guid commentId,
        string reporterUserId,
        string reason,
        string? description,
        CancellationToken cancellationToken)
    {
        var comment = await dbContext.Comments
            .Include(candidate => candidate.Album)
            .SingleOrDefaultAsync(
            candidate => candidate.Id == commentId && !candidate.IsDeleted,
            cancellationToken);
        if (comment is null)
        {
            return new CommentReportCreationResult(CreateCommentReportStatus.CommentNotFound, null);
        }

        if (comment.UserId == reporterUserId)
        {
            return new CommentReportCreationResult(CreateCommentReportStatus.OwnComment, null);
        }

        if (await dbContext.CommentReports.AnyAsync(
                report => report.CommentId == commentId && report.ReporterUserId == reporterUserId,
                cancellationToken))
        {
            return new CommentReportCreationResult(CreateCommentReportStatus.AlreadyReported, null);
        }

        var report = new CommentReport
        {
            Id = Guid.NewGuid(),
            CommentId = commentId,
            ReporterUserId = reporterUserId,
            Reason = reason,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Status = CommentReportStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow
        };
        dbContext.CommentReports.Add(report);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            dbContext.Entry(report).State = EntityState.Detached;
            if (await dbContext.CommentReports.AnyAsync(
                    existing => existing.CommentId == commentId
                        && existing.ReporterUserId == reporterUserId,
                    cancellationToken))
            {
                return new CommentReportCreationResult(CreateCommentReportStatus.AlreadyReported, null);
            }

            throw;
        }

        return new CommentReportCreationResult(
            CreateCommentReportStatus.Created,
            new ProfileCommentReportDto(
                report.Id,
                report.CommentId,
                comment.Album.Title,
                report.Reason,
                report.Description,
                report.Status.ToString(),
                report.CreatedAt,
                null));
    }

    public async Task<IReadOnlyList<ProfileCommentReportDto>> GetProfileReportsAsync(
        string userId,
        CancellationToken cancellationToken) =>
        await dbContext.CommentReports
            .AsNoTracking()
            .Where(report => report.ReporterUserId == userId)
            .OrderByDescending(report => report.CreatedAt)
            .Select(report => new ProfileCommentReportDto(
                report.Id,
                report.CommentId,
                report.Comment.Album.Title,
                report.Reason,
                report.Description,
                report.Status.ToString(),
                report.CreatedAt,
                report.ReviewedAt))
            .ToListAsync(cancellationToken);

    public async Task<PagedResultDto<CommentReportQueueItemDto>> GetPendingQueueAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var pendingComments = dbContext.Comments
            .AsNoTracking()
            .Where(comment => comment.Reports.Any(
                report => report.Status == CommentReportStatus.Pending));
        var totalCount = await pendingComments.CountAsync(cancellationToken);
        var comments = await pendingComments
            .Include(comment => comment.Album)
                .ThenInclude(album => album.Artist)
            .Include(comment => comment.Reports.Where(
                report => report.Status == CommentReportStatus.Pending))
            .OrderByDescending(comment => comment.Reports
                .Where(report => report.Status == CommentReportStatus.Pending)
                .Max(report => report.CreatedAt))
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResultDto<CommentReportQueueItemDto>(
            comments.Select(ToQueueItem).ToArray(),
            page,
            pageSize,
            totalCount,
            (int)Math.Ceiling(totalCount / (double)pageSize));
    }

    public async Task<CommentReportQueueItemDto?> GetPendingCommentReportsAsync(
        Guid commentId,
        CancellationToken cancellationToken)
    {
        var comment = await dbContext.Comments
            .AsNoTracking()
            .Where(comment => comment.Id == commentId
                && comment.Reports.Any(report => report.Status == CommentReportStatus.Pending))
            .Include(comment => comment.Album)
                .ThenInclude(album => album.Artist)
            .Include(comment => comment.Reports.Where(
                report => report.Status == CommentReportStatus.Pending))
            .SingleOrDefaultAsync(cancellationToken);
        return comment is null ? null : ToQueueItem(comment);
    }

    public async Task<ReviewCommentReportsStatus> ReviewAsync(
        Guid commentId,
        string adminUserId,
        bool deleteComment,
        CancellationToken cancellationToken)
    {
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var reports = await dbContext.CommentReports
            .Where(report => report.CommentId == commentId
                && report.Status == CommentReportStatus.Pending)
            .ToListAsync(cancellationToken);
        if (reports.Count == 0)
        {
            return ReviewCommentReportsStatus.NotFound;
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var report in reports)
        {
            report.Status = deleteComment
                ? CommentReportStatus.ActionTaken
                : CommentReportStatus.Dismissed;
            report.ReviewedAt = now;
            report.ReviewedBy = adminUserId;
        }

        if (deleteComment)
        {
            var comment = await dbContext.Comments
                .SingleOrDefaultAsync(candidate => candidate.Id == commentId, cancellationToken)
                ?? throw new InvalidOperationException("A reported comment no longer exists.");
            comment.IsDeleted = true;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await CommitAsync(transaction, cancellationToken);
        return ReviewCommentReportsStatus.Reviewed;
    }

    private static CommentReportQueueItemDto ToQueueItem(Comment comment) =>
        new(
            comment.Id,
            comment.AuthorName,
            comment.AlbumId,
            comment.Album.Title,
            comment.Album.Artist.Name,
            comment.Content,
            comment.CreatedAt,
            comment.Reports.Count(report => report.Status == CommentReportStatus.Pending),
            comment.Reports
                .Where(report => report.Status == CommentReportStatus.Pending)
                .OrderBy(report => report.CreatedAt)
                .Select(report => new CommentReportDetailDto(
                    report.Reason,
                    report.Description,
                    report.CreatedAt))
                .ToArray());

    private Task<IDbContextTransaction?> BeginTransactionAsync(CancellationToken cancellationToken) =>
        dbContext.Database.IsRelational()
            ? BeginRelationalTransactionAsync(cancellationToken)
            : Task.FromResult<IDbContextTransaction?>(null);

    private async Task<IDbContextTransaction?> BeginRelationalTransactionAsync(
        CancellationToken cancellationToken) =>
        await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

    private static async Task CommitAsync(
        IDbContextTransaction? transaction,
        CancellationToken cancellationToken)
    {
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
