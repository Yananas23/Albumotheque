using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Albumotheque.ApiService.Services;

public interface IAlbumSuggestionService
{
    Task<IReadOnlyList<AlbumSuggestionDto>> GetMineAsync(
        string userId,
        CancellationToken cancellationToken);

    Task<AlbumSuggestionDto> CreateAsync(
        string userId,
        CreateAlbumSuggestionRequest request,
        CancellationToken cancellationToken);
}

public sealed class AlbumSuggestionService(AlbumothequeDbContext dbContext) : IAlbumSuggestionService
{
    public async Task<IReadOnlyList<AlbumSuggestionDto>> GetMineAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        var suggestions = await dbContext.AlbumSuggestions
            .AsNoTracking()
            .Where(suggestion => suggestion.UserId == userId)
            .OrderByDescending(suggestion => suggestion.CreatedAt)
            .ToListAsync(cancellationToken);
        return suggestions.Select(ToDto).ToList();
    }

    public async Task<AlbumSuggestionDto> CreateAsync(
        string userId,
        CreateAlbumSuggestionRequest request,
        CancellationToken cancellationToken)
    {
        var suggestion = new AlbumSuggestion
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = request.Title.Trim(),
            ArtistName = request.ArtistName.Trim(),
            ReleaseDate = request.ReleaseDate,
            GenreName = NullIfWhiteSpace(request.GenreName),
            CoverUrl = request.CoverUrl.Trim(),
            Description = NullIfWhiteSpace(request.Description),
            Status = AlbumSuggestionStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow
        };

        dbContext.AlbumSuggestions.Add(suggestion);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToDto(suggestion);
    }

    private static AlbumSuggestionDto ToDto(AlbumSuggestion suggestion) =>
        new(
            suggestion.Id,
            suggestion.Title,
            suggestion.ArtistName,
            suggestion.ReleaseDate,
            suggestion.GenreName,
            suggestion.CoverUrl,
            suggestion.Description,
            suggestion.Status.ToString(),
            suggestion.AdminComment,
            suggestion.CreatedAt,
            suggestion.ReviewedAt);

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
