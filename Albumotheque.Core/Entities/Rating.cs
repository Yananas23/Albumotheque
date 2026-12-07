namespace Albumotheque.Core.Entities;

public sealed class Rating
{
    public Guid Id { get; set; }
    public required string UserId { get; set; }
    public Guid AlbumId { get; set; }
    public Album Album { get; set; } = null!;
    public int Value { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
