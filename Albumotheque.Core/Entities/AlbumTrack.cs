namespace Albumotheque.Core.Entities;

public sealed class AlbumTrack
{
    public Guid Id { get; set; }
    public Guid AlbumId { get; set; }
    public Album Album { get; set; } = null!;
    public int DiscNumber { get; set; }
    public int Position { get; set; }
    public required string Title { get; set; }
    public int? DurationMilliseconds { get; set; }
}
