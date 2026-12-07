namespace Albumotheque.Core.Entities;

public sealed class FeaturedAlbum
{
    public Guid Id { get; set; }
    public Guid AlbumId { get; set; }
    public Album Album { get; set; } = null!;
    public int Position { get; set; }
    public DateTimeOffset FeaturedAt { get; set; }
}
