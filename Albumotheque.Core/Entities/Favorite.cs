namespace Albumotheque.Core.Entities;

public sealed class Favorite
{
    public Guid Id { get; set; }
    public required string UserId { get; set; }
    public Guid AlbumId { get; set; }
    public Album Album { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
}
