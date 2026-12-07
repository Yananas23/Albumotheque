namespace Albumotheque.Core.Entities;

public sealed class Comment
{
    public Guid Id { get; set; }
    public required string UserId { get; set; }
    public Guid AlbumId { get; set; }
    public Album Album { get; set; } = null!;
    public required string AuthorName { get; set; }
    public required string Content { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public ICollection<CommentReport> Reports { get; } = new List<CommentReport>();
}
