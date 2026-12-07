using System.Data;
using Albumotheque.ApiService.Mapping;
using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Albumotheque.ApiService.Services;

public interface IAdminService
{
    Task<AdminStatisticsDto> GetStatisticsAsync(CancellationToken cancellationToken);

    Task<PagedResultDto<AdminCommentDto>> GetCommentsAsync(
        string? search,
        Guid? albumId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<bool> DeleteCommentAsync(
        Guid commentId,
        string adminUserId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FeaturedAlbumAdminDto>> GetFeaturedAlbumsAsync(
        CancellationToken cancellationToken);

    Task<FeaturedAlbumAddResult> AddFeaturedAlbumAsync(
        Guid albumId,
        CancellationToken cancellationToken);

    Task<bool> RemoveFeaturedAlbumAsync(Guid albumId, CancellationToken cancellationToken);

    Task<PagedResultDto<AdminAlbumSearchDto>> SearchAlbumsAsync(
        string query,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<bool> ReorderFeaturedAlbumsAsync(
        IReadOnlyList<Guid> albumIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AdminAlbumSuggestionDto>> GetSuggestionsAsync(
        AlbumSuggestionStatus? status,
        CancellationToken cancellationToken);

    Task<SuggestionReviewResult> ReviewSuggestionAsync(
        Guid suggestionId,
        bool accept,
        string? reason,
        CancellationToken cancellationToken);
}

public enum FeaturedAlbumAddStatus
{
    Added,
    AlbumNotFound,
    AlreadyFeatured,
    LimitReached
}

public sealed record FeaturedAlbumAddResult(
    FeaturedAlbumAddStatus Status,
    FeaturedAlbumAdminDto? FeaturedAlbum);

public enum SuggestionReviewResult
{
    Accepted,
    Rejected,
    NotFound,
    AlreadyProcessed
}

public sealed class AdminService(AlbumothequeDbContext dbContext) : IAdminService
{
    private const int FeaturedAlbumLimit = 5;

    public async Task<AdminStatisticsDto> GetStatisticsAsync(CancellationToken cancellationToken)
    {
        var albumCount = await dbContext.Albums.CountAsync(cancellationToken);
        var commentCount = await dbContext.Comments
            .CountAsync(comment => !comment.IsDeleted, cancellationToken);
        var featuredCount = await dbContext.FeaturedAlbums.CountAsync(cancellationToken);
        var pendingSuggestionCount = await dbContext.AlbumSuggestions
            .CountAsync(suggestion => suggestion.Status == AlbumSuggestionStatus.Pending, cancellationToken);
        var pendingReportCount = await dbContext.CommentReports
            .CountAsync(report => report.Status == CommentReportStatus.Pending, cancellationToken);
        var processedReportCount = await dbContext.CommentReports
            .CountAsync(report => report.Status != CommentReportStatus.Pending, cancellationToken);
        var deletedCommentAfterReportCount = await dbContext.CommentReports
            .Where(report => report.Status == CommentReportStatus.ActionTaken)
            .Select(report => report.CommentId)
            .Distinct()
            .CountAsync(cancellationToken);

        return new AdminStatisticsDto(
            albumCount,
            RegisteredUsers: null,
            commentCount,
            CommentsToModerate: commentCount,
            featuredCount,
            pendingSuggestionCount,
            pendingReportCount,
            processedReportCount,
            deletedCommentAfterReportCount);
    }

    public async Task<PagedResultDto<AdminCommentDto>> GetCommentsAsync(
        string? search,
        Guid? albumId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var comments = dbContext.Comments.AsNoTracking()
            .Where(comment => !comment.IsDeleted);
        if (albumId is Guid selectedAlbumId)
        {
            comments = comments.Where(comment => comment.AlbumId == selectedAlbumId);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var searchTerm = search.Trim();
            comments = comments.Where(comment =>
                comment.Content.Contains(searchTerm)
                || comment.AuthorName.Contains(searchTerm)
                || comment.Album.Title.Contains(searchTerm)
                || comment.Album.Artist.Name.Contains(searchTerm));
        }

        var totalCount = await comments.CountAsync(cancellationToken);
        var items = await comments
            .OrderByDescending(comment => comment.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(comment => new AdminCommentDto(
                comment.Id,
                comment.AuthorName,
                comment.AlbumId,
                comment.Album.Title,
                comment.Album.Artist.Name,
                comment.Content,
                comment.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResultDto<AdminCommentDto>(
            items,
            page,
            pageSize,
            totalCount,
            (int)Math.Ceiling(totalCount / (double)pageSize));
    }

    public async Task<bool> DeleteCommentAsync(
        Guid commentId,
        string adminUserId,
        CancellationToken cancellationToken)
    {
        var comment = await dbContext.Comments
            .SingleOrDefaultAsync(
                candidate => candidate.Id == commentId && !candidate.IsDeleted,
                cancellationToken);
        if (comment is null)
        {
            return false;
        }

        comment.IsDeleted = true;
        var now = DateTimeOffset.UtcNow;
        var pendingReports = await dbContext.CommentReports
            .Where(report => report.CommentId == commentId
                && report.Status == CommentReportStatus.Pending)
            .ToListAsync(cancellationToken);
        foreach (var report in pendingReports)
        {
            report.Status = CommentReportStatus.ActionTaken;
            report.ReviewedAt = now;
            report.ReviewedBy = adminUserId;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<FeaturedAlbumAdminDto>> GetFeaturedAlbumsAsync(
        CancellationToken cancellationToken) =>
        await dbContext.FeaturedAlbums
            .AsNoTracking()
            .OrderBy(featured => featured.Position)
            .Select(featured => new FeaturedAlbumAdminDto(
                featured.Position,
                featured.AlbumId,
                featured.Album.Title,
                featured.Album.Artist.Name,
                featured.Album.CoverUrl,
                featured.FeaturedAt))
            .ToListAsync(cancellationToken);

    public async Task<FeaturedAlbumAddResult> AddFeaturedAlbumAsync(
        Guid albumId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await BeginSerializableTransactionAsync(cancellationToken);

        var album = await dbContext.Albums
            .AsNoTracking()
            .Where(candidate => candidate.Id == albumId)
            .Select(candidate => new
            {
                candidate.Id,
                candidate.Title,
                ArtistName = candidate.Artist.Name,
                candidate.CoverUrl
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (album is null)
        {
            return new FeaturedAlbumAddResult(FeaturedAlbumAddStatus.AlbumNotFound, null);
        }

        var featuredAlbums = await dbContext.FeaturedAlbums
            .AsNoTracking()
            .OrderBy(featured => featured.Position)
            .ToListAsync(cancellationToken);
        var existing = featuredAlbums.SingleOrDefault(featured => featured.AlbumId == albumId);
        if (existing is not null)
        {
            return new FeaturedAlbumAddResult(
                FeaturedAlbumAddStatus.AlreadyFeatured,
                new FeaturedAlbumAdminDto(
                    existing.Position,
                    album.Id,
                    album.Title,
                    album.ArtistName,
                    album.CoverUrl,
                    existing.FeaturedAt));
        }

        if (featuredAlbums.Count >= FeaturedAlbumLimit)
        {
            return new FeaturedAlbumAddResult(FeaturedAlbumAddStatus.LimitReached, null);
        }

        var occupiedPositions = featuredAlbums.Select(featured => featured.Position).ToHashSet();
        var position = Enumerable.Range(1, FeaturedAlbumLimit)
            .First(candidate => !occupiedPositions.Contains(candidate));
        var featured = new FeaturedAlbum
        {
            Id = Guid.NewGuid(),
            AlbumId = albumId,
            Position = position,
            FeaturedAt = DateTimeOffset.UtcNow
        };
        dbContext.FeaturedAlbums.Add(featured);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return new FeaturedAlbumAddResult(
            FeaturedAlbumAddStatus.Added,
            new FeaturedAlbumAdminDto(
                featured.Position,
                album.Id,
                album.Title,
                album.ArtistName,
                album.CoverUrl,
                featured.FeaturedAt));
    }

    public async Task<bool> RemoveFeaturedAlbumAsync(
        Guid albumId,
        CancellationToken cancellationToken)
    {
        var featured = await dbContext.FeaturedAlbums
            .SingleOrDefaultAsync(candidate => candidate.AlbumId == albumId, cancellationToken);
        if (featured is null)
        {
            return false;
        }

        dbContext.FeaturedAlbums.Remove(featured);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<PagedResultDto<AdminAlbumSearchDto>> SearchAlbumsAsync(
        string query,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var searchTerm = query.Trim();
        var albums = dbContext.Albums
            .AsNoTracking()
            .Where(album => album.Title.Contains(searchTerm)
                || album.Artist.Name.Contains(searchTerm)
                || album.Genre.Name.Contains(searchTerm));
        var totalCount = await albums.CountAsync(cancellationToken);
        var items = await albums
            .OrderBy(album => album.Title)
            .ThenBy(album => album.Artist.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(album => new AdminAlbumSearchDto(
                album.Id,
                album.Title,
                album.Artist.Name,
                album.ReleaseDate,
                album.Genre.Name,
                album.CoverUrl,
                album.FeaturedAlbum != null))
            .ToListAsync(cancellationToken);
        return new PagedResultDto<AdminAlbumSearchDto>(
            items,
            page,
            pageSize,
            totalCount,
            (int)Math.Ceiling(totalCount / (double)pageSize));
    }

    public async Task<bool> ReorderFeaturedAlbumsAsync(
        IReadOnlyList<Guid> albumIds,
        CancellationToken cancellationToken)
    {
        await using var transaction = await BeginSerializableTransactionAsync(cancellationToken);
        var featured = await dbContext.FeaturedAlbums
            .OrderBy(item => item.Position)
            .ToListAsync(cancellationToken);
        if (albumIds.Count != featured.Count
            || albumIds.Distinct().Count() != albumIds.Count
            || !albumIds.ToHashSet().SetEquals(featured.Select(item => item.AlbumId)))
        {
            return false;
        }

        if (featured.Count == 0)
        {
            return true;
        }

        var temporaryOffset = featured.Count + featured.Max(item => item.Position) + 1;
        foreach (var item in featured)
        {
            item.Position += temporaryOffset;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        var positions = albumIds
            .Select((albumId, index) => (albumId, Position: index + 1))
            .ToDictionary(item => item.albumId, item => item.Position);
        foreach (var item in featured)
        {
            item.Position = positions[item.AlbumId];
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return true;
    }

    public async Task<IReadOnlyList<AdminAlbumSuggestionDto>> GetSuggestionsAsync(
        AlbumSuggestionStatus? status,
        CancellationToken cancellationToken)
    {
        var query = dbContext.AlbumSuggestions.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(suggestion => suggestion.Status == status.Value);
        }

        var suggestions = await query
            .OrderBy(suggestion => suggestion.Status)
            .ThenByDescending(suggestion => suggestion.CreatedAt)
            .ToListAsync(cancellationToken);
        return suggestions.Select(ToAdminDto).ToList();
    }

    public async Task<SuggestionReviewResult> ReviewSuggestionAsync(
        Guid suggestionId,
        bool accept,
        string? reason,
        CancellationToken cancellationToken)
    {
        await using var transaction = await BeginSerializableTransactionAsync(cancellationToken);
        var suggestion = await dbContext.AlbumSuggestions
            .SingleOrDefaultAsync(candidate => candidate.Id == suggestionId, cancellationToken);
        if (suggestion is null)
        {
            return SuggestionReviewResult.NotFound;
        }

        if (suggestion.Status != AlbumSuggestionStatus.Pending)
        {
            return SuggestionReviewResult.AlreadyProcessed;
        }

        var now = DateTimeOffset.UtcNow;
        if (accept)
        {
            await AddSuggestedAlbumIfMissingAsync(suggestion, now, cancellationToken);
            suggestion.Status = AlbumSuggestionStatus.Accepted;
            suggestion.AdminComment = null;
        }
        else
        {
            suggestion.Status = AlbumSuggestionStatus.Rejected;
            suggestion.AdminComment = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        }

        suggestion.ReviewedAt = now;
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return accept ? SuggestionReviewResult.Accepted : SuggestionReviewResult.Rejected;
    }

    private async Task AddSuggestedAlbumIfMissingAsync(
        AlbumSuggestion suggestion,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var artistName = suggestion.ArtistName.Trim();
        var artist = await dbContext.Artists
            .SingleOrDefaultAsync(candidate => candidate.Name == artistName, cancellationToken);
        if (artist is null)
        {
            artist = new Artist { Id = Guid.NewGuid(), Name = artistName };
            dbContext.Artists.Add(artist);
        }

        var genreName = string.IsNullOrWhiteSpace(suggestion.GenreName)
            ? "Autres"
            : suggestion.GenreName.Trim();
        var genre = await dbContext.Genres
            .SingleOrDefaultAsync(candidate => candidate.Name == genreName, cancellationToken);
        if (genre is null)
        {
            genre = new Genre { Id = Guid.NewGuid(), Name = genreName };
            dbContext.Genres.Add(genre);
        }

        var albumExists = await dbContext.Albums.AnyAsync(
            album => album.Title == suggestion.Title.Trim() && album.Artist.Name == artistName,
            cancellationToken);
        if (albumExists)
        {
            return;
        }

        dbContext.Albums.Add(new Album
        {
            Id = Guid.NewGuid(),
            Title = suggestion.Title.Trim(),
            Artist = artist,
            ReleaseDate = suggestion.ReleaseDate,
            CoverUrl = suggestion.CoverUrl,
            Description = suggestion.Description,
            Genre = genre,
            CreatedAt = now
        });
    }

    private Task<IDbContextTransaction?> BeginSerializableTransactionAsync(
        CancellationToken cancellationToken) =>
        dbContext.Database.IsRelational()
            ? BeginTransactionAsync(cancellationToken)
            : Task.FromResult<IDbContextTransaction?>(null);

    private async Task<IDbContextTransaction?> BeginTransactionAsync(
        CancellationToken cancellationToken) =>
        await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

    private static AdminAlbumSuggestionDto ToAdminDto(AlbumSuggestion suggestion) =>
        new(
            suggestion.Id,
            suggestion.UserId,
            suggestion.Title,
            suggestion.ArtistName,
            suggestion.ReleaseDate,
            suggestion.GenreName,
            suggestion.CoverUrl,
            suggestion.Description,
            suggestion.Status.ToString(),
            suggestion.AdminComment,
            suggestion.CreatedAt,
            suggestion.ReviewedAt);
}
