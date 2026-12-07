namespace Albumotheque.Contracts;

/// <summary>Compact public information about an album.</summary>
public sealed record AlbumSummaryDto(
    Guid Id,
    string Title,
    string ArtistName,
    DateOnly ReleaseDate,
    string GenreName,
    string CoverUrl,
    double? AverageRating,
    int RatingCount,
    int FavoriteCount,
    int CommentCount);

/// <summary>Full public information about an album.</summary>
public sealed record AlbumDetailDto(
    Guid Id,
    string Title,
    Guid ArtistId,
    string ArtistName,
    DateOnly ReleaseDate,
    Guid GenreId,
    string GenreName,
    string CoverUrl,
    string? Description,
    DateTimeOffset CreatedAt,
    double? AverageRating,
    int RatingCount,
    int FavoriteCount,
    int CommentCount,
    bool IsFeatured);

/// <summary>A music genre available for catalogue filtering.</summary>
public sealed record GenreDto(Guid Id, string Name);

/// <summary>A page of results and its pagination metadata.</summary>
public sealed record PagedResultDto<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

/// <summary>Information about a favorite associated with the current user.</summary>
public sealed record FavoriteResponse(Guid AlbumId, DateTimeOffset CreatedAt);

/// <summary>Aggregate rating information for an album.</summary>
public sealed record RatingSummaryResponse(Guid AlbumId, double? AverageRating, int RatingCount);

/// <summary>The current user's rating, if one has been submitted.</summary>
public sealed record MyRatingResponse(
    Guid AlbumId,
    int? Value,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt);

/// <summary>A persisted rating for an album.</summary>
public sealed record RatingResponse(
    Guid AlbumId,
    int Value,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>Payload used to create or replace the current user's album rating.</summary>
public sealed record RateAlbumRequest
{
    [System.ComponentModel.DataAnnotations.Range(1, 5)]
    public required int Value { get; init; }
}

/// <summary>A comment displayed on an album page.</summary>
public sealed record CommentDto(
    Guid Id,
    Guid AlbumId,
    string AuthorName,
    string Content,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>A comment and its album title for the current user's profile.</summary>
public sealed record ProfileCommentDto(
    Guid Id,
    Guid AlbumId,
    string AlbumTitle,
    string Content,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>Identity information returned for the authenticated profile.</summary>
public sealed record ProfileIdentityDto(string UserId, string? UserName, string? Email);

/// <summary>A rating and album details shown in the current user's profile.</summary>
public sealed record ProfileRatingDto(
    Guid AlbumId,
    string AlbumTitle,
    string ArtistName,
    string CoverUrl,
    int Value,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>A suggestion and its processing status shown to its owner.</summary>
public sealed record AlbumSuggestionDto(
    Guid Id,
    string Title,
    string ArtistName,
    DateOnly ReleaseDate,
    string? GenreName,
    string CoverUrl,
    string? Description,
    string Status,
    string? AdminComment,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt);

/// <summary>Payload used to submit an album suggestion.</summary>
public sealed record CreateAlbumSuggestionRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(200)]
    public required string Title { get; init; }

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(160)]
    public required string ArtistName { get; init; }

    public required DateOnly ReleaseDate { get; init; }

    [System.ComponentModel.DataAnnotations.StringLength(80)]
    public string? GenreName { get; init; }

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(2048)]
    public required string CoverUrl { get; init; }

    [System.ComponentModel.DataAnnotations.StringLength(4000)]
    public string? Description { get; init; }
}

/// <summary>Summary counters for the administrator dashboard.</summary>
public sealed record AdminStatisticsDto(
    int TotalAlbums,
    int? RegisteredUsers,
    int TotalComments,
    int CommentsToModerate,
    int FeaturedAlbumCount,
    int PendingSuggestionCount);

/// <summary>A comment with its author and album information for moderation.</summary>
public sealed record AdminCommentDto(
    Guid Id,
    string AuthorName,
    Guid AlbumId,
    string AlbumTitle,
    string ArtistName,
    string Content,
    DateTimeOffset CreatedAt);

/// <summary>A featured album and its display order.</summary>
public sealed record FeaturedAlbumAdminDto(
    int Position,
    Guid AlbumId,
    string Title,
    string ArtistName,
    string CoverUrl,
    DateTimeOffset FeaturedAt);

/// <summary>An album suggestion with submitter identity for administrative review.</summary>
public sealed record AdminAlbumSuggestionDto(
    Guid Id,
    string UserId,
    string Title,
    string ArtistName,
    DateOnly ReleaseDate,
    string? GenreName,
    string CoverUrl,
    string? Description,
    string Status,
    string? AdminComment,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt);

/// <summary>Optional feedback recorded when an administrator rejects a suggestion.</summary>
public sealed record RejectAlbumSuggestionRequest
{
    [System.ComponentModel.DataAnnotations.StringLength(1000)]
    public string? Reason { get; init; }
}

/// <summary>Payload used to create or update a comment.</summary>
public sealed record SaveCommentRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(2000)]
    public required string Content { get; set; }
}
