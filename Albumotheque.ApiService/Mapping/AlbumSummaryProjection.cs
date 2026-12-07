using Albumotheque.Contracts;
using Albumotheque.Core.Entities;

namespace Albumotheque.ApiService.Mapping;

internal static class AlbumSummaryProjection
{
    public static IQueryable<AlbumSummaryDto> ToSummaryDtos(this IQueryable<Album> albums) =>
        albums.Select(album => new AlbumSummaryDto(
            album.Id,
            album.Title,
            album.Artist.Name,
            album.ReleaseDate,
            album.Genre.Name,
            album.CoverUrl,
            album.Ratings.Count == 0
                ? (double?)null
                : album.Ratings.Average(rating => (double)rating.Value),
            album.Ratings.Count,
            album.Favorites.Count,
            album.Comments.Count(comment => !comment.IsDeleted)));
}
