using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.ApiService.Services;

public interface ICommentService
{
    Task<IReadOnlyList<CommentDto>?> GetAlbumCommentsAsync(
        Guid albumId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ProfileCommentDto>> GetProfileCommentsAsync(
        string userId,
        CancellationToken cancellationToken);

    Task<CommentDto?> AddCommentAsync(
        string userId,
        string authorName,
        Guid albumId,
        string content,
        CancellationToken cancellationToken);

    Task<CommentDto?> UpdateCommentAsync(
        string userId,
        Guid commentId,
        string content,
        CancellationToken cancellationToken);

    Task<bool> DeleteCommentAsync(
        string userId,
        Guid commentId,
        bool isAdmin,
        CancellationToken cancellationToken);
}

public sealed class CommentService(AlbumothequeDbContext dbContext) : ICommentService
{
    public async Task<IReadOnlyList<CommentDto>?> GetAlbumCommentsAsync(
        Guid albumId,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.Albums.AnyAsync(album => album.Id == albumId, cancellationToken))
        {
            return null;
        }

        return await dbContext.Comments
            .AsNoTracking()
            .Where(comment => comment.AlbumId == albumId && !comment.IsDeleted)
            .OrderByDescending(comment => comment.CreatedAt)
            .Select(comment => new CommentDto(
                comment.Id,
                comment.AlbumId,
                comment.AuthorName,
                comment.Content,
                comment.CreatedAt,
                comment.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProfileCommentDto>> GetProfileCommentsAsync(
        string userId,
        CancellationToken cancellationToken) =>
        await dbContext.Comments
            .AsNoTracking()
            .Where(comment => comment.UserId == userId && !comment.IsDeleted)
            .OrderByDescending(comment => comment.CreatedAt)
            .Select(comment => new ProfileCommentDto(
                comment.Id,
                comment.AlbumId,
                comment.Album.Title,
                comment.Content,
                comment.CreatedAt,
                comment.UpdatedAt))
            .ToListAsync(cancellationToken);

    public async Task<CommentDto?> AddCommentAsync(
        string userId,
        string authorName,
        Guid albumId,
        string content,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.Albums.AnyAsync(album => album.Id == albumId, cancellationToken))
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        var comment = new Comment
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            AlbumId = albumId,
            AuthorName = authorName,
            Content = content,
            CreatedAt = now,
            UpdatedAt = now
        };
        dbContext.Comments.Add(comment);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToDto(comment);
    }

    public async Task<CommentDto?> UpdateCommentAsync(
        string userId,
        Guid commentId,
        string content,
        CancellationToken cancellationToken)
    {
        var comment = await dbContext.Comments.SingleOrDefaultAsync(
            candidate => candidate.Id == commentId
                && candidate.UserId == userId
                && !candidate.IsDeleted,
            cancellationToken);
        if (comment is null)
        {
            return null;
        }

        comment.Content = content;
        comment.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToDto(comment);
    }

    public async Task<bool> DeleteCommentAsync(
        string userId,
        Guid commentId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var comment = await dbContext.Comments.SingleOrDefaultAsync(
            candidate => candidate.Id == commentId
                && !candidate.IsDeleted
                && (isAdmin || candidate.UserId == userId),
            cancellationToken);
        if (comment is null)
        {
            return false;
        }

        comment.IsDeleted = true;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static CommentDto ToDto(Comment comment) =>
        new(
            comment.Id,
            comment.AlbumId,
            comment.AuthorName,
            comment.Content,
            comment.CreatedAt,
            comment.UpdatedAt);
}
