using System.Net.Http.Json;
using System.Text.Json;
using Albumotheque.Contracts;

namespace Albumotheque.Web.Client.Services;

public sealed class PublicCatalogClient(HttpClient httpClient)
{
    public Task<List<GenreDto>?> GetGenresAsync(CancellationToken cancellationToken = default) =>
        httpClient.GetFromJsonAsync<List<GenreDto>>("api/genres", cancellationToken);

    public Task<PagedResultDto<AlbumSummaryDto>?> GetAlbumsAsync(
        string? search,
        Guid? genreId,
        string sortBy,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>
        {
            $"page={page}",
            $"pageSize={pageSize}",
            $"sortBy={Uri.EscapeDataString(sortBy)}"
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");
        }

        if (genreId.HasValue)
        {
            query.Add($"genreId={genreId.Value}");
        }

        return httpClient.GetFromJsonAsync<PagedResultDto<AlbumSummaryDto>>(
            $"api/albums?{string.Join("&", query)}",
            cancellationToken);
    }

    public async Task<AlbumDetailDto?> GetAlbumAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync($"api/albums/{id}", cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AlbumDetailDto>(cancellationToken)
            ?? throw new JsonException("The album detail response is empty.");
    }

    public async Task<List<CommentDto>?> GetCommentsAsync(
        Guid albumId,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync(
            $"api/albums/{albumId}/comments",
            cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<CommentDto>>(cancellationToken)
            ?? throw new JsonException("The album comments response is empty.");
    }
}
