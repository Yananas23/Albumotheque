using System.Net;
using System.Text;
using Albumotheque.ApiService.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Albumotheque.Tests;

public sealed class ITunesMusicClientTests
{
    [Fact]
    public async Task Search_and_lookup_map_Apple_metadata_tracks_and_store_link()
    {
        var handler = new StubHandler((request, _) =>
        {
            var response = request.RequestUri!.AbsolutePath.EndsWith("/search", StringComparison.Ordinal)
                ? JsonResponse(
                    """
                    {
                      "resultCount": 1,
                      "results": [{
                        "wrapperType": "collection",
                        "collectionId": 123456789,
                        "artistId": 1234,
                        "collectionName": "Éclats",
                        "artistName": "Aurore",
                        "releaseDate": "2022-04-15T07:00:00Z",
                        "primaryGenreName": "Indie",
                        "artworkUrl100": "https://is1-ssl.mzstatic.com/image/thumb/Music/cover100x100bb.jpg",
                        "collectionViewUrl": "https://music.apple.com/fr/album/eclats/123456789",
                        "trackCount": 2
                      }]
                    }
                    """)
                : JsonResponse(
                    """
                    {
                      "resultCount": 3,
                      "results": [
                        {
                          "wrapperType": "collection",
                          "collectionId": 123456789,
                          "artistId": 1234,
                          "collectionName": "Éclats",
                          "artistName": "Aurore",
                          "releaseDate": "2022-04-15T07:00:00Z",
                          "primaryGenreName": "Indie",
                          "artworkUrl100": "https://is1-ssl.mzstatic.com/image/thumb/Music/cover100x100bb.jpg",
                          "collectionViewUrl": "https://music.apple.com/fr/album/eclats/123456789",
                          "trackCount": 2
                        },
                        {
                          "wrapperType": "track",
                          "collectionId": 123456789,
                          "trackId": 9991,
                          "trackName": "Ouverture",
                          "trackNumber": 1,
                          "discNumber": 1,
                          "trackTimeMillis": 180000
                        },
                        {
                          "wrapperType": "track",
                          "collectionId": 123456789,
                          "trackId": 9992,
                          "trackName": "Retour",
                          "trackNumber": 2,
                          "discNumber": 1
                        }
                      ]
                    }
                    """);
            return Task.FromResult(response);
        });
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var gate = new ITunesRequestGate(TimeSpan.Zero);
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var client = new ITunesMusicClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://itunes.apple.com/") },
            cache,
            gate,
            loggerFactory.CreateLogger<ITunesMusicClient>());

        var search = await client.SearchAlbumsAsync("Éclats", "Aurore", CancellationToken.None);
        var album = await client.GetAlbumAsync(123456789, CancellationToken.None);

        var searchResult = Assert.Single(search);
        Assert.Equal(123456789, searchResult.CollectionId);
        Assert.Equal("Indie", searchResult.GenreName);
        Assert.Equal(new DateOnly(2022, 4, 15), searchResult.ReleaseDate);
        Assert.Equal("https://music.apple.com/fr/album/eclats/123456789", searchResult.AppleStoreUrl);
        Assert.Equal("https://is1-ssl.mzstatic.com/image/thumb/Music/cover100x100bb.jpg", searchResult.CoverUrl);
        Assert.NotNull(album);
        Assert.Equal(2, album.Tracks.Count);
        Assert.Equal(180000, album.Tracks[0].DurationMilliseconds);
        Assert.Null(album.Tracks[1].DurationMilliseconds);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Contains("entity=album", handler.Requests[0]!.Query);
        Assert.Contains("country=fr", handler.Requests[0]!.Query);
        Assert.Contains("entity=song", handler.Requests[1]!.Query);
    }

    [Fact]
    public async Task Non_Apple_artwork_is_replaced_and_cached_search_does_not_repeat_request()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(JsonResponse(
            """
            {
              "results": [{
                "collectionId": 42,
                "collectionName": "Album",
                "artistName": "Artiste",
                "artworkUrl100": "http://example.test/cover.jpg",
                "collectionViewUrl": "https://example.test/album",
                "trackCount": 1
              }]
            }
            """)));
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var gate = new ITunesRequestGate(TimeSpan.Zero);
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var client = new ITunesMusicClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://itunes.apple.com/") },
            cache,
            gate,
            loggerFactory.CreateLogger<ITunesMusicClient>());

        var first = await client.SearchAlbumsAsync("Album", null, CancellationToken.None);
        var second = await client.SearchAlbumsAsync("Album", null, CancellationToken.None);

        Assert.Equal("/images/covers/album-cover.svg", Assert.Single(first).CoverUrl);
        Assert.Null(first[0].AppleStoreUrl);
        Assert.Equal(first, second);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Search_can_use_an_artist_without_an_album_title()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(JsonResponse("""{"results":[]}""")));
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var gate = new ITunesRequestGate(TimeSpan.Zero);
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var client = new ITunesMusicClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://itunes.apple.com/") },
            cache,
            gate,
            loggerFactory.CreateLogger<ITunesMusicClient>());

        var results = await client.SearchAlbumsAsync(null, "Aurore", CancellationToken.None);

        Assert.Empty(results);
        Assert.Contains("term=Aurore", Assert.Single(handler.Requests)!.Query);
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        : HttpMessageHandler
    {
        public List<Uri?> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri);
            return handler(request, cancellationToken);
        }
    }
}
