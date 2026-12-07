using Albumotheque.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.Infrastructure.Data;

internal static class CatalogSeedData
{
    private static readonly Guid[] ArtistIds =
    [
        Guid.Parse("10000000-0000-0000-0000-000000000001"),
        Guid.Parse("10000000-0000-0000-0000-000000000002"),
        Guid.Parse("10000000-0000-0000-0000-000000000003"),
        Guid.Parse("10000000-0000-0000-0000-000000000004"),
        Guid.Parse("10000000-0000-0000-0000-000000000005"),
        Guid.Parse("10000000-0000-0000-0000-000000000006"),
        Guid.Parse("10000000-0000-0000-0000-000000000007"),
        Guid.Parse("10000000-0000-0000-0000-000000000008")
    ];

    private static readonly Guid[] GenreIds =
    [
        Guid.Parse("20000000-0000-0000-0000-000000000001"),
        Guid.Parse("20000000-0000-0000-0000-000000000002"),
        Guid.Parse("20000000-0000-0000-0000-000000000003"),
        Guid.Parse("20000000-0000-0000-0000-000000000004"),
        Guid.Parse("20000000-0000-0000-0000-000000000005"),
        Guid.Parse("20000000-0000-0000-0000-000000000006")
    ];

    private static readonly Guid[] AlbumIds =
    [
        Guid.Parse("30000000-0000-0000-0000-000000000001"),
        Guid.Parse("30000000-0000-0000-0000-000000000002"),
        Guid.Parse("30000000-0000-0000-0000-000000000003"),
        Guid.Parse("30000000-0000-0000-0000-000000000004"),
        Guid.Parse("30000000-0000-0000-0000-000000000005"),
        Guid.Parse("30000000-0000-0000-0000-000000000006"),
        Guid.Parse("30000000-0000-0000-0000-000000000007"),
        Guid.Parse("30000000-0000-0000-0000-000000000008"),
        Guid.Parse("30000000-0000-0000-0000-000000000009"),
        Guid.Parse("30000000-0000-0000-0000-000000000010"),
        Guid.Parse("30000000-0000-0000-0000-000000000011"),
        Guid.Parse("30000000-0000-0000-0000-000000000012"),
        Guid.Parse("30000000-0000-0000-0000-000000000013"),
        Guid.Parse("30000000-0000-0000-0000-000000000014"),
        Guid.Parse("30000000-0000-0000-0000-000000000015")
    ];

    private static readonly DateTimeOffset SeedTimestamp =
        new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    public static void SeedCatalog(this ModelBuilder modelBuilder)
    {
        var artists = new[]
        {
            new Artist { Id = ArtistIds[0], Name = "Les Heures Claires", Biography = "Un trio indépendant aux arrangements délicats." },
            new Artist { Id = ArtistIds[1], Name = "Milo Varenne", Biography = "Auteur-compositeur entre soul et chanson." },
            new Artist { Id = ArtistIds[2], Name = "Nébuleuse", Biography = "Duo électronique aux textures organiques." },
            new Artist { Id = ArtistIds[3], Name = "Sanae", Biography = "Une voix jazz portée par un quartet acoustique." },
            new Artist { Id = ArtistIds[4], Name = "Orage Lent", Biography = "Guitares lumineuses et rythmes contemplatifs." },
            new Artist { Id = ArtistIds[5], Name = "Kairo", Biography = "Producteur hip-hop aux productions cinématographiques." },
            new Artist { Id = ArtistIds[6], Name = "Les Jardins", Biography = "Un collectif qui mêle pop et influences soul." },
            new Artist { Id = ArtistIds[7], Name = "Noéa", Biography = "Compositrice indépendante aux mélodies intimistes." }
        };

        var genres = new[]
        {
            new Genre { Id = GenreIds[0], Name = "Indie pop" },
            new Genre { Id = GenreIds[1], Name = "Soul" },
            new Genre { Id = GenreIds[2], Name = "Électronique" },
            new Genre { Id = GenreIds[3], Name = "Jazz" },
            new Genre { Id = GenreIds[4], Name = "Rock alternatif" },
            new Genre { Id = GenreIds[5], Name = "Hip-hop" }
        };

        var albums = new[]
        {
            CreateAlbum(0, "Les villes endormies", 0, 0, new DateOnly(2026, 10, 14), "Des chansons feutrées pour les retours tardifs."),
            CreateAlbum(1, "Peau de lumière", 1, 1, new DateOnly(2026, 9, 2), "Une exploration chaleureuse de la soul contemporaine."),
            CreateAlbum(2, "Cartographie des rêves", 2, 2, new DateOnly(2026, 8, 21), "Des paysages électroniques en mouvement."),
            CreateAlbum(3, "Le bleu des heures", 3, 3, new DateOnly(2026, 7, 11), "Un quartet de jazz entre élégance et spontanéité."),
            CreateAlbum(4, "Au bord du jour", 4, 4, new DateOnly(2026, 6, 5), "Des guitares amples et une énergie contenue."),
            CreateAlbum(5, "Lignes de fuite", 5, 5, new DateOnly(2026, 5, 23), "Un récit hip-hop construit comme un court métrage."),
            CreateAlbum(6, "Jardin intérieur", 6, 0, new DateOnly(2026, 4, 17), "Une pop lumineuse aux accents soul."),
            CreateAlbum(7, "Les choses simples", 7, 1, new DateOnly(2026, 3, 6), "Des arrangements sobres autour de la voix."),
            CreateAlbum(8, "Constellations", 2, 2, new DateOnly(2026, 2, 13), "Un album nocturne fait de synthétiseurs analogiques."),
            CreateAlbum(9, "La chambre d'écho", 5, 5, new DateOnly(2026, 1, 9), "Des boucles et des histoires de quartier."),
            CreateAlbum(10, "L'autre saison", 0, 0, new DateOnly(2025, 11, 28), "Un carnet de chansons aux refrains délicats."),
            CreateAlbum(11, "Après la pluie", 4, 4, new DateOnly(2025, 10, 3), "Un disque de rock ample et mélodique."),
            CreateAlbum(12, "Velours", 3, 3, new DateOnly(2025, 8, 15), "Une session jazz intimiste enregistrée en direct."),
            CreateAlbum(13, "Matière première", 1, 1, new DateOnly(2025, 6, 20), "La voix et le groove au cœur de chaque morceau."),
            CreateAlbum(14, "Fenêtres ouvertes", 6, 0, new DateOnly(2025, 4, 4), "Un album collectif tourné vers les beaux jours.")
        };

        var featuredAlbums = new[]
        {
            new FeaturedAlbum { Id = Guid.Parse("40000000-0000-0000-0000-000000000001"), AlbumId = AlbumIds[0], Position = 1, FeaturedAt = SeedTimestamp },
            new FeaturedAlbum { Id = Guid.Parse("40000000-0000-0000-0000-000000000002"), AlbumId = AlbumIds[2], Position = 2, FeaturedAt = SeedTimestamp },
            new FeaturedAlbum { Id = Guid.Parse("40000000-0000-0000-0000-000000000003"), AlbumId = AlbumIds[5], Position = 3, FeaturedAt = SeedTimestamp }
        };

        modelBuilder.Entity<Artist>().HasData(artists);
        modelBuilder.Entity<Genre>().HasData(genres);
        modelBuilder.Entity<Album>().HasData(albums);
        modelBuilder.Entity<FeaturedAlbum>().HasData(featuredAlbums);
    }

    private static Album CreateAlbum(
        int index,
        string title,
        int artistIndex,
        int genreIndex,
        DateOnly releaseDate,
        string description) =>
        new()
        {
            Id = AlbumIds[index],
            Title = title,
            ArtistId = ArtistIds[artistIndex],
            GenreId = GenreIds[genreIndex],
            ReleaseDate = releaseDate,
            CoverUrl = "/images/covers/album-cover.svg",
            Description = description,
            CreatedAt = SeedTimestamp
        };
}
