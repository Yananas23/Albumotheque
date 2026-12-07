using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Albumotheque.ApiService.Mapping;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.ApiService.Endpoints;

public static class AlbumEndpoints
{
    public static IEndpointRouteBuilder MapAlbumEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var albums = endpoints.MapGroup("/api/albums").WithTags("Albums");

        albums.MapGet("/", GetAlbums).AllowAnonymous();
        albums.MapGet("/search", SearchAlbums).AllowAnonymous();
        albums.MapGet("/latest", GetLatestAlbums).AllowAnonymous();
        albums.MapGet("/featured", GetFeaturedAlbums).AllowAnonymous();
        albums.MapGet("/popular", GetPopularAlbums).AllowAnonymous();
        albums.MapGet("/{id:guid}", GetAlbum).AllowAnonymous();

        endpoints.MapGet("/api/genres", GetGenres)
            .WithTags("Genres")
            .AllowAnonymous();

        return endpoints;
    }

    private static async Task<IResult> GetAlbums(
        AlbumothequeDbContext dbContext,
        string? search,
        Guid? genreId,
        string? sortBy,
        int page = 1,
        int pageSize = 12,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = new Dictionary<string, string[]>();
        var offset = ((long)page - 1) * pageSize;
        if (page < 1 || offset > int.MaxValue)
        {
            validationErrors[nameof(page)] =
                ["Page must be positive and within the supported range."];
        }

        if (pageSize is < 1 or > 50)
        {
            validationErrors[nameof(pageSize)] = ["Page size must be between 1 and 50."];
        }

        if (search?.Length > 200)
        {
            validationErrors[nameof(search)] = ["Search text cannot exceed 200 characters."];
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        var normalizedSort = string.IsNullOrWhiteSpace(sortBy)
            ? "date"
            : sortBy.Trim().ToLowerInvariant();
        if (normalizedSort is not ("date" or "rating" or "popular"))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(sortBy)] = ["Sort by date, rating, or popular."]
            });
        }

        var albums = dbContext.Albums.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var searchTerm = search.Trim();
            albums = albums.Where(album =>
                album.Title.Contains(searchTerm) || album.Artist.Name.Contains(searchTerm));
        }

        if (genreId.HasValue)
        {
            albums = albums.Where(album => album.GenreId == genreId.Value);
        }

        var totalCount = await albums.CountAsync(cancellationToken);
        var items = await SortAlbums(albums, normalizedSort)
            .Skip((int)offset)
            .Take(pageSize)
            .ToSummaryDtos()
            .ToListAsync(cancellationToken);

        return Results.Ok(new PagedResultDto<AlbumSummaryDto>(
            items,
            page,
            pageSize,
            totalCount,
            (int)Math.Ceiling(totalCount / (double)pageSize)));
    }

    private static async Task<IResult> SearchAlbums(
        AlbumothequeDbContext dbContext,
        string? q,
        Guid? genreId,
        string? sortBy,
        int page = 1,
        int pageSize = 12,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(q)] = ["Search text is required."]
            });
        }

        return await GetAlbums(dbContext, q, genreId, sortBy, page, pageSize, cancellationToken);
    }

    private static async Task<IResult> GetLatestAlbums(
        AlbumothequeDbContext dbContext,
        int count = 12,
        CancellationToken cancellationToken = default)
    {
        if (count is < 1 or > 50)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(count)] = ["Count must be between 1 and 50."]
            });
        }

        var albums = await dbContext.Albums
            .AsNoTracking()
            .OrderByDescending(album => album.ReleaseDate)
            .ThenBy(album => album.Title)
            .Take(count)
            .ToSummaryDtos()
            .ToListAsync(cancellationToken);

        return Results.Ok(albums);
    }

    private static async Task<IResult> GetFeaturedAlbums(
        AlbumothequeDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var albums = await dbContext.FeaturedAlbums
            .AsNoTracking()
            .OrderBy(featured => featured.Position)
            .Select(featured => featured.Album)
            .ToSummaryDtos()
            .ToListAsync(cancellationToken);

        return Results.Ok(albums);
    }

    private static async Task<IResult> GetPopularAlbums(
        AlbumothequeDbContext dbContext,
        int count = 12,
        CancellationToken cancellationToken = default)
    {
        if (count is < 1 or > 50)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(count)] = ["Count must be between 1 and 50."]
            });
        }

        var albums = await SortAlbums(
                dbContext.Albums.AsNoTracking(),
                "popular")
            .Take(count)
            .ToSummaryDtos()
            .ToListAsync(cancellationToken);

        return Results.Ok(albums);
    }

    private static async Task<IResult> GetAlbum(
        AlbumothequeDbContext dbContext,
        Guid id,
        CancellationToken cancellationToken)
    {
        var album = await dbContext.Albums
            .AsNoTracking()
            .Where(candidate => candidate.Id == id)
            .Select(candidate => new AlbumDetailDto(
                candidate.Id,
                candidate.Title,
                candidate.ArtistId,
                candidate.Artist.Name,
                candidate.ReleaseDate,
                candidate.GenreId,
                candidate.Genre.Name,
                candidate.CoverUrl,
                candidate.Description,
                candidate.CreatedAt,
                candidate.Ratings.Count == 0
                    ? (double?)null
                    : candidate.Ratings.Average(rating => (double)rating.Value),
                candidate.Ratings.Count,
                candidate.Favorites.Count,
                candidate.Comments.Count(comment => !comment.IsDeleted),
                candidate.FeaturedAlbum != null,
                candidate.AppleStoreUrl,
                candidate.Tracks
                    .OrderBy(track => track.DiscNumber)
                    .ThenBy(track => track.Position)
                    .Select(track => new AlbumTrackDto(
                        track.DiscNumber,
                        track.Position,
                        track.Title,
                        track.DurationMilliseconds))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);

        return album is null ? Results.NotFound() : Results.Ok(album);
    }

    private static async Task<IResult> GetGenres(
        AlbumothequeDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var genres = await dbContext.Genres
            .AsNoTracking()
            .OrderBy(genre => genre.Name)
            .Select(genre => new GenreDto(genre.Id, genre.Name))
            .ToListAsync(cancellationToken);

        return Results.Ok(genres);
    }

    private static IOrderedQueryable<Album> SortAlbums(
        IQueryable<Album> albums,
        string sortBy) =>
        sortBy switch
        {
            "rating" => albums
                .OrderByDescending(album =>
                    album.Ratings.Average(rating => (double?)rating.Value) ?? 0d)
                .ThenByDescending(album => album.Ratings.Count)
                .ThenBy(album => album.Title),
            "popular" => albums
            .OrderByDescending(album =>
                album.Ratings.Count + album.Favorites.Count
                + album.Comments.Count(comment => !comment.IsDeleted))
                .ThenByDescending(album =>
                    album.Ratings.Average(rating => (double?)rating.Value) ?? 0d)
                .ThenBy(album => album.Title),
            _ => albums
                .OrderByDescending(album => album.ReleaseDate)
                .ThenBy(album => album.Title)
        };
}
