using System.Net.Http.Json;
using System.Text.Json;
using Albumotheque.Contracts;
using Microsoft.Extensions.Logging;

namespace Albumotheque.Tests;

public class WebTests
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(3);

    [Fact]
    public async Task WebShellAndPublicCatalogReturnExpectedResponses()
    {
        // Arrange
        using var startupCancellation = new CancellationTokenSource(StartupTimeout);
        var startupCancellationToken = startupCancellation.Token;

        var previousCiValue = Environment.GetEnvironmentVariable("CI");
        IDistributedApplicationTestingBuilder appHost;
        try
        {
            Environment.SetEnvironmentVariable("CI", "true");
            appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Albumotheque_AppHost>(
                startupCancellationToken);
        }
        finally
        {
            Environment.SetEnvironmentVariable("CI", previousCiValue);
        }

        appHost.Services.AddLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Debug);
            logging.AddFilter(appHost.Environment.ApplicationName, LogLevel.Debug);
            logging.AddFilter("Aspire.", LogLevel.Debug);
            logging.AddSimpleConsole(options =>
            {
                options.SingleLine = true;
                options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffK ";
            });
        });
        appHost.Services.ConfigureHttpClientDefaults(clientBuilder =>
        {
            clientBuilder.AddStandardResilienceHandler();
        });

        await using var app = await appHost.BuildAsync(startupCancellationToken)
            .WaitAsync(StartupTimeout, startupCancellationToken);
        await app.StartAsync(startupCancellationToken).WaitAsync(StartupTimeout, startupCancellationToken);

        // Act
        var httpClient = app.CreateHttpClient("webfrontend", "http");
        await app.ResourceNotifications.WaitForResourceHealthyAsync("webfrontend", startupCancellationToken)
            .WaitAsync(StartupTimeout, startupCancellationToken);

        using var requestCancellation = new CancellationTokenSource(RequestTimeout);
        var cancellationToken = requestCancellation.Token;
        var response = await httpClient.GetAsync("/", cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        var protectedClientRouteResponse = await httpClient.GetAsync("/profile", cancellationToken);
        var coverResponse = await httpClient.GetAsync("/images/covers/album-cover.svg", cancellationToken);
        var authenticationScriptResponse = await httpClient.GetAsync(
            "/_content/Microsoft.AspNetCore.Components.WebAssembly.Authentication/AuthenticationService.js",
            cancellationToken);
        var authConfigResponse = await httpClient.GetAsync("/auth/config", cancellationToken);
        var authConfig = await authConfigResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var apiClient = app.CreateHttpClient("apiservice", "http");
        var albumsResponse = await apiClient.GetAsync(
            "/api/albums?page=1&pageSize=4&sortBy=date",
            cancellationToken);
        var albums = await albumsResponse.Content.ReadFromJsonAsync<PagedResultDto<AlbumSummaryDto>>(
            cancellationToken);
        var firstAlbumId = albums!.Items[0].Id;
        var genresResponse = await apiClient.GetAsync("/api/genres", cancellationToken);
        var genres = await genresResponse.Content.ReadFromJsonAsync<List<GenreDto>>(cancellationToken);
        var featuredResponse = await apiClient.GetAsync("/api/albums/featured", cancellationToken);
        var featuredAlbums = await featuredResponse.Content.ReadFromJsonAsync<List<AlbumSummaryDto>>(
            cancellationToken);
        var latestResponse = await apiClient.GetAsync("/api/albums/latest?count=5", cancellationToken);
        var latestAlbums = await latestResponse.Content.ReadFromJsonAsync<List<AlbumSummaryDto>>(
            cancellationToken);
        var popularResponse = await apiClient.GetAsync("/api/albums/popular?count=3", cancellationToken);
        var popularAlbums = await popularResponse.Content.ReadFromJsonAsync<List<AlbumSummaryDto>>(
            cancellationToken);
        var searchResponse = await apiClient.GetAsync(
            "/api/albums/search?q=N%C3%A9buleuse",
            cancellationToken);
        var searchResults = await searchResponse.Content.ReadFromJsonAsync<PagedResultDto<AlbumSummaryDto>>(
            cancellationToken);
        var emptySearchResponse = await apiClient.GetAsync("/api/albums/search", cancellationToken);
        var invalidPageResponse = await apiClient.GetAsync(
            "/api/albums?page=1&pageSize=0",
            cancellationToken);
        var oversizedPageResponse = await apiClient.GetAsync(
            "/api/albums?page=2147483647&pageSize=50",
            cancellationToken);
        var detailResponse = await apiClient.GetAsync(
            $"/api/albums/{firstAlbumId}",
            cancellationToken);
        var albumRatingsResponse = await apiClient.GetAsync(
            $"/api/albums/{firstAlbumId}/ratings",
            cancellationToken);
        var albumRatingSummary = await albumRatingsResponse.Content
            .ReadFromJsonAsync<RatingSummaryResponse>(cancellationToken);
        var albumCommentsResponse = await apiClient.GetAsync(
            $"/api/albums/{firstAlbumId}/comments",
            cancellationToken);
        var albumComments = await albumCommentsResponse.Content
            .ReadFromJsonAsync<List<CommentDto>>(cancellationToken);
        var demoAlbumId = Guid.Parse("30000000-0000-0000-0000-000000000002");
        var demoRatingsResponse = await apiClient.GetAsync(
            $"/api/albums/{demoAlbumId}/ratings",
            cancellationToken);
        var demoRatingSummary = await demoRatingsResponse.Content
            .ReadFromJsonAsync<RatingSummaryResponse>(cancellationToken);
        var demoCommentsResponse = await apiClient.GetAsync(
            $"/api/albums/{demoAlbumId}/comments",
            cancellationToken);
        var demoComments = await demoCommentsResponse.Content
            .ReadFromJsonAsync<List<CommentDto>>(cancellationToken);
        var anonymousFavoritesResponse = await apiClient.GetAsync("/api/favorites", cancellationToken);
        var anonymousRatingResponse = await apiClient.GetAsync(
            $"/api/albums/{firstAlbumId}/ratings/me",
            cancellationToken);
        var anonymousProfileCommentsResponse = await apiClient.GetAsync(
            "/api/profile/comments",
            cancellationToken);
        var anonymousProfileRatingsResponse = await apiClient.GetAsync(
            "/api/profile/ratings",
            cancellationToken);
        var anonymousSuggestionsResponse = await apiClient.GetAsync(
            "/api/profile/suggestions",
            cancellationToken);
        var anonymousAdminStatisticsResponse = await apiClient.GetAsync(
            "/api/admin/statistics",
            cancellationToken);
        var anonymousAdminCommentsResponse = await apiClient.GetAsync(
            "/api/admin/comments",
            cancellationToken);
        var anonymousAdminFeaturedResponse = await apiClient.GetAsync(
            "/api/admin/featured",
            cancellationToken);
        var anonymousAdminSuggestionsResponse = await apiClient.GetAsync(
            "/api/admin/suggestions",
            cancellationToken);
        var anonymousFavoritePostResponse = await apiClient.PostAsync(
            $"/api/favorites/{firstAlbumId}",
            content: null,
            cancellationToken: cancellationToken);
        var anonymousRatingPostResponse = await apiClient.PostAsJsonAsync(
            $"/api/albums/{firstAlbumId}/ratings",
            new RateAlbumRequest { Value = 4 },
            cancellationToken);
        var anonymousCommentPostResponse = await apiClient.PostAsJsonAsync(
            $"/api/albums/{firstAlbumId}/comments",
            new SaveCommentRequest { Content = "Commentaire anonyme" },
            cancellationToken);
        var anonymousCommentUpdateResponse = await apiClient.PutAsJsonAsync(
            $"/api/comments/{Guid.NewGuid()}",
            new SaveCommentRequest { Content = "Modification anonyme" },
            cancellationToken);
        var anonymousCommentDeleteResponse = await apiClient.DeleteAsync(
            $"/api/comments/{Guid.NewGuid()}",
            cancellationToken);
        var anonymousSuggestionPostResponse = await apiClient.PostAsJsonAsync(
            "/api/profile/suggestions",
            new CreateAlbumSuggestionRequest
            {
                Title = "Album proposé",
                ArtistName = "Artiste",
                ReleaseDate = new DateOnly(2024, 1, 1),
                CoverUrl = "https://example.test/cover.jpg"
            },
            cancellationToken);
        var profileResponse = await apiClient.GetAsync("/api/profile", cancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("blazor.web.js", content);
        Assert.Contains("AuthenticationService.js", content);
        Assert.True(
            protectedClientRouteResponse.StatusCode == HttpStatusCode.OK,
            await protectedClientRouteResponse.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(HttpStatusCode.OK, coverResponse.StatusCode);
        Assert.Equal("image/svg+xml", coverResponse.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.OK, authenticationScriptResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, authConfigResponse.StatusCode);
        Assert.EndsWith("/realms/albumotheque", authConfig.GetProperty("authority").GetString());
        Assert.StartsWith("http", authConfig.GetProperty("apiBaseUrl").GetString());
        Assert.Equal(HttpStatusCode.OK, albumsResponse.StatusCode);
        Assert.NotNull(albums);
        Assert.Equal(15, albums.TotalCount);
        Assert.Equal(4, albums.Items.Count);
        Assert.Equal(4, albums.TotalPages);
        Assert.True(albums.Items[0].ReleaseDate >= albums.Items[1].ReleaseDate);
        Assert.Equal(HttpStatusCode.OK, genresResponse.StatusCode);
        Assert.Equal(6, genres?.Count);
        Assert.Equal(HttpStatusCode.OK, featuredResponse.StatusCode);
        Assert.Equal(3, featuredAlbums?.Count);
        Assert.Equal(HttpStatusCode.OK, latestResponse.StatusCode);
        Assert.Equal(5, latestAlbums?.Count);
        Assert.True(latestAlbums![0].ReleaseDate >= latestAlbums[1].ReleaseDate);
        Assert.Equal(HttpStatusCode.OK, popularResponse.StatusCode);
        Assert.Equal(3, popularAlbums?.Count);
        Assert.Equal(HttpStatusCode.OK, searchResponse.StatusCode);
        Assert.Equal(2, searchResults?.TotalCount);
        Assert.Equal(HttpStatusCode.BadRequest, emptySearchResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPageResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, oversizedPageResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, albumRatingsResponse.StatusCode);
        Assert.NotNull(albumRatingSummary);
        Assert.Equal(0, albumRatingSummary.RatingCount);
        Assert.Null(albumRatingSummary.AverageRating);
        Assert.Equal(HttpStatusCode.OK, albumCommentsResponse.StatusCode);
        Assert.Empty(albumComments!);
        Assert.Equal(HttpStatusCode.OK, demoRatingsResponse.StatusCode);
        Assert.NotNull(demoRatingSummary);
        Assert.True(demoRatingSummary.RatingCount >= 3);
        Assert.Equal(HttpStatusCode.OK, demoCommentsResponse.StatusCode);
        Assert.NotEmpty(demoComments!);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousFavoritesResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousRatingResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousFavoritePostResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousRatingPostResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousProfileCommentsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousProfileRatingsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousSuggestionsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousAdminStatisticsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousAdminCommentsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousAdminFeaturedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousAdminSuggestionsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCommentPostResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCommentUpdateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCommentDeleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousSuggestionPostResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, profileResponse.StatusCode);
    }
}
