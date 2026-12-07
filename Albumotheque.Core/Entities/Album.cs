namespace Albumotheque.Core.Entities;

public sealed class Album
{
    public Guid Id { get; set; }
    public required string Title { get; set; }
    public Guid ArtistId { get; set; }
    public Artist Artist { get; set; } = null!;
    public DateOnly ReleaseDate { get; set; }
    public required string CoverUrl { get; set; }
    public string? Description { get; set; }
    public Guid? MusicBrainzId { get; set; }
    public long? AppleCollectionId { get; set; }
    public string? AppleStoreUrl { get; set; }
    public Guid GenreId { get; set; }
    public Genre Genre { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<Favorite> Favorites { get; } = new List<Favorite>();
    public ICollection<Rating> Ratings { get; } = new List<Rating>();
    public ICollection<Comment> Comments { get; } = new List<Comment>();
    public ICollection<AlbumTrack> Tracks { get; } = new List<AlbumTrack>();
    public FeaturedAlbum? FeaturedAlbum { get; set; }
}
