using Albumotheque.ApiService.Mapping;
using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.ApiService.Services;

public interface IAlbumInteractionService
{
    Task<IReadOnlyList<AlbumSummaryDto>> GetFavoritesAsync(
        string userId,
        CancellationToken cancellationToken);

    Task<FavoriteResponse?> GetFavoriteAsync(
        string userId,
        Guid albumId,
        CancellationToken cancellationToken);

    Task<FavoriteAddResult> AddFavoriteAsync(
        string userId,
        Guid albumId,
        CancellationToken cancellationToken);

    Task<bool> RemoveFavoriteAsync(
        string userId,
        Guid albumId,
        CancellationToken cancellationToken);

    Task<RatingSummaryResponse?> GetRatingSummaryAsync(
        Guid albumId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ProfileRatingDto>> GetProfileRatingsAsync(
        string userId,
        CancellationToken cancellationToken);

    Task<MyRatingResponse?> GetMyRatingAsync(
        string userId,
        Guid albumId,
        CancellationToken cancellationToken);

    Task<RatingSaveResult?> SaveRatingAsync(
        string userId,
        Guid albumId,
        int value,
        CancellationToken cancellationToken);
}

public sealed record FavoriteAddResult(FavoriteResponse? Favorite, bool Created);

public sealed record RatingSaveResult(RatingResponse Rating, bool Created);

public sealed class AlbumInteractionService(AlbumothequeDbContext dbContext)
    : IAlbumInteractionService
{
    public async Task<IReadOnlyList<AlbumSummaryDto>> GetFavoritesAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        return await dbContext.Favorites
            .AsNoTracking()
            .Where(favorite => favorite.UserId == userId)
            .OrderByDescending(favorite => favorite.CreatedAt)
            .Select(favorite => favorite.Album)
            .ToSummaryDtos()
            .ToListAsync(cancellationToken);
    }

    public Task<FavoriteResponse?> GetFavoriteAsync(
        string userId,
        Guid albumId,
        CancellationToken cancellationToken) =>
        dbContext.Favorites
            .AsNoTracking()
            .Where(favorite => favorite.UserId == userId && favorite.AlbumId == albumId)
            .Select(favorite => new FavoriteResponse(favorite.AlbumId, favorite.CreatedAt))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<FavoriteAddResult> AddFavoriteAsync(
        string userId,
        Guid albumId,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.Albums.AnyAsync(album => album.Id == albumId, cancellationToken))
        {
            return new FavoriteAddResult(null, false);
        }

        var existing = await dbContext.Favorites
            .AsNoTracking()
            .SingleOrDefaultAsync(
                favorite => favorite.UserId == userId && favorite.AlbumId == albumId,
                cancellationToken);
        if (existing is not null)
        {
            return new FavoriteAddResult(
                new FavoriteResponse(existing.AlbumId, existing.CreatedAt),
                false);
        }

        var favorite = new Favorite
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            AlbumId = albumId,
            CreatedAt = DateTimeOffset.UtcNow
        };
        dbContext.Favorites.Add(favorite);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            dbContext.Entry(favorite).State = EntityState.Detached;
            var concurrentlyAdded = await dbContext.Favorites
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    candidate => candidate.UserId == userId && candidate.AlbumId == albumId,
                    cancellationToken);
            if (concurrentlyAdded is null)
            {
                throw;
            }

            return new FavoriteAddResult(
                new FavoriteResponse(concurrentlyAdded.AlbumId, concurrentlyAdded.CreatedAt),
                false);
        }

        return new FavoriteAddResult(
            new FavoriteResponse(favorite.AlbumId, favorite.CreatedAt),
            true);
    }

    public async Task<bool> RemoveFavoriteAsync(
        string userId,
        Guid albumId,
        CancellationToken cancellationToken)
    {
        var favorite = await dbContext.Favorites
            .SingleOrDefaultAsync(
                candidate => candidate.UserId == userId && candidate.AlbumId == albumId,
                cancellationToken);
        if (favorite is null)
        {
            return false;
        }

        dbContext.Favorites.Remove(favorite);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<RatingSummaryResponse?> GetRatingSummaryAsync(
        Guid albumId,
        CancellationToken cancellationToken) =>
        dbContext.Albums
            .AsNoTracking()
            .Where(album => album.Id == albumId)
            .Select(album => new RatingSummaryResponse(
                album.Id,
                album.Ratings.Count == 0
                    ? (double?)null
                    : album.Ratings.Average(rating => (double)rating.Value),
                album.Ratings.Count))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ProfileRatingDto>> GetProfileRatingsAsync(
        string userId,
        CancellationToken cancellationToken) =>
        await dbContext.Ratings
            .AsNoTracking()
            .Where(rating => rating.UserId == userId)
            .OrderByDescending(rating => rating.UpdatedAt)
            .Select(rating => new ProfileRatingDto(
                rating.AlbumId,
                rating.Album.Title,
                rating.Album.Artist.Name,
                rating.Album.CoverUrl,
                rating.Value,
                rating.CreatedAt,
                rating.UpdatedAt))
            .ToListAsync(cancellationToken);

    public async Task<MyRatingResponse?> GetMyRatingAsync(
        string userId,
        Guid albumId,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.Albums.AnyAsync(album => album.Id == albumId, cancellationToken))
        {
            return null;
        }

        var rating = await dbContext.Ratings
            .AsNoTracking()
            .SingleOrDefaultAsync(
                candidate => candidate.UserId == userId && candidate.AlbumId == albumId,
                cancellationToken);

        return new MyRatingResponse(
            albumId,
            rating?.Value,
            rating?.CreatedAt,
            rating?.UpdatedAt);
    }

    public async Task<RatingSaveResult?> SaveRatingAsync(
        string userId,
        Guid albumId,
        int value,
        CancellationToken cancellationToken)
    {
        if (value is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "A rating must be between 1 and 5.");
        }

        if (!await dbContext.Albums.AnyAsync(album => album.Id == albumId, cancellationToken))
        {
            return null;
        }

        var existingRating = await dbContext.Ratings
            .SingleOrDefaultAsync(
                candidate => candidate.UserId == userId && candidate.AlbumId == albumId,
                cancellationToken);
        var created = existingRating is null;
        var now = DateTimeOffset.UtcNow;
        var rating = existingRating ?? new Rating
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            AlbumId = albumId,
            Value = value,
            CreatedAt = now,
            UpdatedAt = now
        };

        if (created)
        {
            dbContext.Ratings.Add(rating);
        }
        else
        {
            rating.Value = value;
            rating.UpdatedAt = now;
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (created && IsUniqueConstraintViolation(exception))
        {
            dbContext.Entry(rating).State = EntityState.Detached;
            var concurrentlyCreated = await dbContext.Ratings
                .SingleOrDefaultAsync(
                    candidate => candidate.UserId == userId && candidate.AlbumId == albumId,
                    cancellationToken);
            if (concurrentlyCreated is null)
            {
                throw;
            }

            concurrentlyCreated.Value = value;
            concurrentlyCreated.UpdatedAt = now;
            await dbContext.SaveChangesAsync(cancellationToken);
            rating = concurrentlyCreated;
            created = false;
        }

        return new RatingSaveResult(
            new RatingResponse(rating.AlbumId, rating.Value, rating.CreatedAt, rating.UpdatedAt),
            created);
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
