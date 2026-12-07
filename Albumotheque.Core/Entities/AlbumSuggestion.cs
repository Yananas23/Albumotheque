namespace Albumotheque.Core.Entities;

public sealed class AlbumSuggestion
{
    public Guid Id { get; set; }
    public required string UserId { get; set; }
    public required string Title { get; set; }
    public required string ArtistName { get; set; }
    public DateOnly ReleaseDate { get; set; }
    public string? GenreName { get; set; }
    public required string CoverUrl { get; set; }
    public string? Description { get; set; }
    public AlbumSuggestionStatus Status { get; set; } = AlbumSuggestionStatus.Pending;
    public string? AdminComment { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
}
