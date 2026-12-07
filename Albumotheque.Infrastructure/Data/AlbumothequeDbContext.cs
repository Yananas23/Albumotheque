using Albumotheque.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.Infrastructure.Data;

public sealed class AlbumothequeDbContext(DbContextOptions<AlbumothequeDbContext> options)
    : DbContext(options)
{
    public DbSet<Album> Albums => Set<Album>();
    public DbSet<AlbumTrack> AlbumTracks => Set<AlbumTrack>();
    public DbSet<Artist> Artists => Set<Artist>();
    public DbSet<Genre> Genres => Set<Genre>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<Rating> Ratings => Set<Rating>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<CommentReport> CommentReports => Set<CommentReport>();
    public DbSet<AlbumSuggestion> AlbumSuggestions => Set<AlbumSuggestion>();
    public DbSet<FeaturedAlbum> FeaturedAlbums => Set<FeaturedAlbum>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureArtists(modelBuilder);
        ConfigureGenres(modelBuilder);
        ConfigureAlbums(modelBuilder);
        ConfigureAlbumTracks(modelBuilder);
        ConfigureFavorites(modelBuilder);
        ConfigureRatings(modelBuilder);
        ConfigureComments(modelBuilder);
        ConfigureCommentReports(modelBuilder);
        ConfigureSuggestions(modelBuilder);
        ConfigureFeaturedAlbums(modelBuilder);

        modelBuilder.SeedCatalog();
    }

    private static void ConfigureArtists(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Artist>(entity =>
        {
            entity.HasKey(artist => artist.Id);
            entity.Property(artist => artist.Name).HasMaxLength(160).IsRequired();
            entity.Property(artist => artist.Biography).HasMaxLength(2000);
            entity.Property(artist => artist.ImageUrl).HasMaxLength(2048);
            entity.HasIndex(artist => artist.Name).IsUnique();
            entity.HasIndex(artist => artist.MusicBrainzId)
                .IsUnique()
                .HasFilter("[MusicBrainzId] IS NOT NULL");
        });
    }

    private static void ConfigureGenres(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Genre>(entity =>
        {
            entity.HasKey(genre => genre.Id);
            entity.Property(genre => genre.Name).HasMaxLength(80).IsRequired();
            entity.HasIndex(genre => genre.Name).IsUnique();
        });
    }

    private static void ConfigureAlbums(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Album>(entity =>
        {
            entity.HasKey(album => album.Id);
            entity.Property(album => album.Title).HasMaxLength(200).IsRequired();
            entity.Property(album => album.CoverUrl).HasMaxLength(2048).IsRequired();
            entity.Property(album => album.Description).HasMaxLength(4000);
            entity.Property(album => album.AppleStoreUrl).HasMaxLength(2048);
            entity.Property(album => album.CreatedAt).IsRequired();
            entity.HasIndex(album => album.AppleCollectionId)
                .IsUnique()
                .HasFilter("[AppleCollectionId] IS NOT NULL");
            entity.HasIndex(album => album.MusicBrainzId)
                .IsUnique()
                .HasFilter("[MusicBrainzId] IS NOT NULL");
            entity.HasIndex(album => new { album.ArtistId, album.Title }).IsUnique();
            entity.HasIndex(album => album.ReleaseDate);

            entity.HasOne(album => album.Artist)
                .WithMany(artist => artist.Albums)
                .HasForeignKey(album => album.ArtistId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(album => album.Genre)
                .WithMany(genre => genre.Albums)
                .HasForeignKey(album => album.GenreId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAlbumTracks(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AlbumTrack>(entity =>
        {
            entity.HasKey(track => track.Id);
            entity.Property(track => track.Title).HasMaxLength(300).IsRequired();
            entity.HasIndex(track => new { track.AlbumId, track.DiscNumber, track.Position }).IsUnique();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_AlbumTracks_Position",
                "[DiscNumber] > 0 AND [Position] > 0 AND ([DurationMilliseconds] IS NULL OR [DurationMilliseconds] >= 0)"));
            entity.HasOne(track => track.Album)
                .WithMany(album => album.Tracks)
                .HasForeignKey(track => track.AlbumId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureFavorites(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Favorite>(entity =>
        {
            entity.HasKey(favorite => favorite.Id);
            entity.Property(favorite => favorite.UserId).HasMaxLength(255).IsRequired();
            entity.HasIndex(favorite => new { favorite.UserId, favorite.AlbumId }).IsUnique();
            entity.HasIndex(favorite => new { favorite.UserId, favorite.CreatedAt });
            entity.HasOne(favorite => favorite.Album)
                .WithMany(album => album.Favorites)
                .HasForeignKey(favorite => favorite.AlbumId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureRatings(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Rating>(entity =>
        {
            entity.HasKey(rating => rating.Id);
            entity.Property(rating => rating.UserId).HasMaxLength(255).IsRequired();
            entity.HasIndex(rating => new { rating.UserId, rating.AlbumId }).IsUnique();
            entity.HasIndex(rating => rating.AlbumId);
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Ratings_Value",
                "[Value] >= 1 AND [Value] <= 5"));
            entity.HasOne(rating => rating.Album)
                .WithMany(album => album.Ratings)
                .HasForeignKey(rating => rating.AlbumId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureComments(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Comment>(entity =>
        {
            entity.HasKey(comment => comment.Id);
            entity.Property(comment => comment.UserId).HasMaxLength(255).IsRequired();
            entity.Property(comment => comment.AuthorName).HasMaxLength(100).IsRequired();
            entity.Property(comment => comment.Content).HasMaxLength(2000).IsRequired();
            entity.HasIndex(comment => new { comment.UserId, comment.CreatedAt });
            entity.HasIndex(comment => new { comment.AlbumId, comment.CreatedAt });
            entity.HasOne(comment => comment.Album)
                .WithMany(album => album.Comments)
                .HasForeignKey(comment => comment.AlbumId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureSuggestions(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AlbumSuggestion>(entity =>
        {
            entity.HasKey(suggestion => suggestion.Id);
            entity.Property(suggestion => suggestion.UserId).HasMaxLength(255).IsRequired();
            entity.Property(suggestion => suggestion.Title).HasMaxLength(200).IsRequired();
            entity.Property(suggestion => suggestion.ArtistName).HasMaxLength(160).IsRequired();
            entity.Property(suggestion => suggestion.GenreName).HasMaxLength(80);
            entity.Property(suggestion => suggestion.CoverUrl).HasMaxLength(2048).IsRequired();
            entity.Property(suggestion => suggestion.Description).HasMaxLength(4000);
            entity.Property(suggestion => suggestion.Status)
                .HasConversion<string>()
                .HasMaxLength(16);
            entity.Property(suggestion => suggestion.AdminComment).HasMaxLength(1000);
            entity.HasIndex(suggestion => new { suggestion.UserId, suggestion.CreatedAt });
            entity.HasIndex(suggestion => new { suggestion.Status, suggestion.CreatedAt });
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_AlbumSuggestions_Status",
                "[Status] IN ('Pending', 'Accepted', 'Rejected')"));
        });
    }

    private static void ConfigureCommentReports(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CommentReport>(entity =>
        {
            entity.HasKey(report => report.Id);
            entity.Property(report => report.ReporterUserId).HasMaxLength(255).IsRequired();
            entity.Property(report => report.Reason).HasMaxLength(32).IsRequired();
            entity.Property(report => report.Description).HasMaxLength(1000);
            entity.Property(report => report.Status).HasConversion<string>().HasMaxLength(16);
            entity.Property(report => report.ReviewedBy).HasMaxLength(255);
            entity.HasIndex(report => new { report.CommentId, report.ReporterUserId }).IsUnique();
            entity.HasIndex(report => new { report.Status, report.CreatedAt });
            entity.HasOne(report => report.Comment)
                .WithMany(comment => comment.Reports)
                .HasForeignKey(report => report.CommentId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureFeaturedAlbums(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FeaturedAlbum>(entity =>
        {
            entity.HasKey(featured => featured.Id);
            entity.HasIndex(featured => featured.AlbumId).IsUnique();
            entity.HasIndex(featured => featured.Position).IsUnique();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_FeaturedAlbums_Position",
                "[Position] > 0"));
            entity.HasOne(featured => featured.Album)
                .WithOne(album => album.FeaturedAlbum)
                .HasForeignKey<FeaturedAlbum>(featured => featured.AlbumId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
