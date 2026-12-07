using Albumotheque.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.Infrastructure.Data;

public static class DemoInteractionSeedData
{
    private static readonly Rating[] Ratings =
    [
        CreateRating(1, 2, "demo-user-ana", 5, new(2026, 10, 4, 12, 0, 0, TimeSpan.Zero)),
        CreateRating(2, 2, "demo-user-milo", 4, new(2026, 10, 6, 12, 0, 0, TimeSpan.Zero)),
        CreateRating(3, 2, "demo-user-sana", 5, new(2026, 10, 8, 12, 0, 0, TimeSpan.Zero)),
        CreateRating(4, 3, "demo-user-ana", 5, new(2026, 10, 12, 12, 0, 0, TimeSpan.Zero)),
        CreateRating(5, 3, "demo-user-milo", 4, new(2026, 10, 14, 12, 0, 0, TimeSpan.Zero)),
        CreateRating(6, 6, "demo-user-sana", 5, new(2026, 10, 18, 12, 0, 0, TimeSpan.Zero)),
        CreateRating(7, 6, "demo-user-noe", 4, new(2026, 10, 20, 12, 0, 0, TimeSpan.Zero)),
        CreateRating(8, 10, "demo-user-ana", 5, new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero)),
        CreateRating(9, 12, "demo-user-milo", 4, new(2026, 10, 28, 12, 0, 0, TimeSpan.Zero))
    ];

    private static readonly Comment[] Comments =
    [
        CreateComment(1, 2, "demo-user-ana", "Ana", "Une belle énergie du début à la fin.", new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero)),
        CreateComment(2, 3, "demo-user-milo", "Milo", "Les textures électroniques restent en tête après l'écoute.", new(2026, 10, 13, 12, 0, 0, TimeSpan.Zero)),
        CreateComment(3, 6, "demo-user-sana", "Sana", "Un récit sonore très bien construit.", new(2026, 10, 19, 12, 0, 0, TimeSpan.Zero)),
        CreateComment(4, 10, "demo-user-noe", "Noé", "Un disque que l'on redécouvre à chaque écoute.", new(2026, 10, 25, 12, 0, 0, TimeSpan.Zero)),
        CreateComment(5, 12, "demo-user-ana", "Ana", "La prise de son donne une vraie proximité.", new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero))
    ];

    private static readonly AlbumSuggestion[] PendingSuggestions =
    [
        new()
        {
            Id = Id(60000000, 1),
            UserId = "demo-user-ana",
            Title = "Les saisons inversées",
            ArtistName = "Éloi Marin",
            ReleaseDate = new DateOnly(2024, 5, 17),
            GenreName = "Indie pop",
            CoverUrl = "/images/covers/album-cover.svg",
            Description = "Une proposition de pop délicate autour des paysages de bord de mer.",
            Status = AlbumSuggestionStatus.Pending,
            CreatedAt = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero)
        },
        new()
        {
            Id = Id(60000000, 2),
            UserId = "demo-user-milo",
            Title = "L'atelier des ombres",
            ArtistName = "Collectif Minuit",
            ReleaseDate = new DateOnly(2023, 9, 8),
            GenreName = "Jazz",
            CoverUrl = "/images/covers/album-cover.svg",
            Description = "Un album de jazz contemporain enregistré en petite formation.",
            Status = AlbumSuggestionStatus.Pending,
            CreatedAt = new DateTimeOffset(2026, 11, 5, 12, 0, 0, TimeSpan.Zero)
        },
        new()
        {
            Id = Id(60000000, 3),
            UserId = "demo-user-sana",
            Title = "Lignes de sel",
            ArtistName = "Iris K.",
            ReleaseDate = new DateOnly(2025, 2, 14),
            GenreName = "Électronique",
            CoverUrl = "/images/covers/album-cover.svg",
            Description = "Des compositions électroniques inspirées par les marées.",
            Status = AlbumSuggestionStatus.Pending,
            CreatedAt = new DateTimeOffset(2026, 11, 9, 12, 0, 0, TimeSpan.Zero)
        }
    ];

    public static async Task SeedAsync(
        AlbumothequeDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var ratingIds = Ratings.Select(rating => rating.Id).ToArray();
        var existingRatingIds = await dbContext.Ratings
            .Where(rating => ratingIds.Contains(rating.Id))
            .Select(rating => rating.Id)
            .ToHashSetAsync(cancellationToken);
        dbContext.Ratings.AddRange(Ratings.Where(rating => !existingRatingIds.Contains(rating.Id)));

        var commentIds = Comments.Select(comment => comment.Id).ToArray();
        var existingCommentIds = await dbContext.Comments
            .Where(comment => commentIds.Contains(comment.Id))
            .Select(comment => comment.Id)
            .ToHashSetAsync(cancellationToken);
        dbContext.Comments.AddRange(Comments.Where(comment => !existingCommentIds.Contains(comment.Id)));

        var suggestionIds = PendingSuggestions.Select(suggestion => suggestion.Id).ToArray();
        var existingSuggestionIds = await dbContext.AlbumSuggestions
            .Where(suggestion => suggestionIds.Contains(suggestion.Id))
            .Select(suggestion => suggestion.Id)
            .ToHashSetAsync(cancellationToken);
        dbContext.AlbumSuggestions.AddRange(
            PendingSuggestions.Where(suggestion => !existingSuggestionIds.Contains(suggestion.Id)));

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static Rating CreateRating(
        int id,
        int albumIndex,
        string userId,
        int value,
        DateTimeOffset createdAt) =>
        new()
        {
            Id = Id(50000000, id),
            UserId = userId,
            AlbumId = AlbumId(albumIndex),
            Value = value,
            CreatedAt = createdAt,
            UpdatedAt = createdAt
        };

    private static Comment CreateComment(
        int id,
        int albumIndex,
        string userId,
        string authorName,
        string content,
        DateTimeOffset createdAt) =>
        new()
        {
            Id = Id(51000000, id),
            UserId = userId,
            AlbumId = AlbumId(albumIndex),
            AuthorName = authorName,
            Content = content,
            CreatedAt = createdAt,
            UpdatedAt = createdAt
        };

    private static Guid AlbumId(int albumIndex) =>
        Guid.Parse($"30000000-0000-0000-0000-{albumIndex:D12}");

    private static Guid Id(int prefix, int id) =>
        Guid.Parse($"{prefix:D8}-0000-0000-0000-{id:D12}");
}
