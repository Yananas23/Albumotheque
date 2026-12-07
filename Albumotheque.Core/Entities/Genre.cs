namespace Albumotheque.Core.Entities;

public sealed class Genre
{
    public Guid Id { get; set; }
    public required string Name { get; set; }

    public ICollection<Album> Albums { get; } = new List<Album>();
}
