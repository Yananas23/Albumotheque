namespace Albumotheque.Core.Entities;

public sealed class Artist
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public Guid? MusicBrainzId { get; set; }
    public string? Biography { get; set; }
    public string? ImageUrl { get; set; }

    public ICollection<Album> Albums { get; } = new List<Album>();
}
