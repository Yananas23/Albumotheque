using System.Diagnostics;
using System.Net;
using System.Text;
using Albumotheque.ApiService.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Albumotheque.Tests;

public sealed class MusicBrainzClientTests
{
    [Fact]
    public async Task Search_returns_release_metadata_and_uses_cover_archive_availability()
    {
        var releaseId = Guid.Parse("da12b7a4-d7ce-4a46-9e4e-bd51306f16b2");
        var artistId = Guid.Parse("ae1b1a6c-3a5b-4c33-9d8c-332caa05dc31");
        var musicBrainzHandler = new StubHandler((_, _) => Task.FromResult(JsonResponse(
            $$"""
            {
              "releases": [{
                "id": "{{releaseId}}",
                "title": "Éclats",
                "date": "2022-04-15",
                "artist-credit": [{
                  "name": "Aurore",
                  "joinphrase": "",
                  "artist": { "id": "{{artistId}}", "name": "Aurore" }
                }]
              }]
            }
            """)));
        var coverArtHandler = new StubHandler((_, _) => Task.FromResult(JsonResponse(
            """{"images":[{"front":true}]}""")));
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var gate = new MusicBrainzRequestGate();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var client = CreateClient(
            musicBrainzHandler,
            coverArtHandler,
            cache,
            gate,
            loggerFactory);

        var releases = await client.SearchReleasesAsync("Éclats", "Aurore", CancellationToken.None);

        var release = Assert.Single(releases);
        Assert.Equal(releaseId, release.MusicBrainzId);
        Assert.Equal(artistId, release.ArtistMusicBrainzId);
        Assert.Equal("Aurore", release.ArtistName);
        Assert.Equal(new DateOnly(2022, 4, 15), release.ReleaseDate);
        Assert.True(release.CoverAvailable);
        Assert.Equal(
            $"https://coverartarchive.org/release/{releaseId:D}/front-250",
            release.CoverUrl);
        Assert.Empty(release.Tracks);
        Assert.Single(musicBrainzHandler.Requests);
        Assert.Single(coverArtHandler.Requests);
    }

    [Fact]
    public async Task Release_details_map_tracks_and_use_local_fallback_when_cover_is_missing()
    {
        var releaseId = Guid.Parse("8f2f48fa-89cf-4d10-b62d-f7dc215de145");
        var musicBrainzHandler = new StubHandler((_, _) => Task.FromResult(JsonResponse(
            """
            {
              "id": "8f2f48fa-89cf-4d10-b62d-f7dc215de145",
              "title": "Les saisons",
              "date": "2020",
              "artist-credit": [{
                "name": "Les Passagers",
                "artist": { "id": "ae1b1a6c-3a5b-4c33-9d8c-332caa05dc31", "name": "Les Passagers" }
              }],
              "media": [{
                "position": 1,
                "tracks": [
                  { "position": 1, "title": "Ouverture", "length": 180000 },
                  { "position": 2, "title": "Retour", "length": null }
                ]
              }]
            }
            """)));
        var coverArtHandler = new StubHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.NotFound)));
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var gate = new MusicBrainzRequestGate();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var client = CreateClient(
            musicBrainzHandler,
            coverArtHandler,
            cache,
            gate,
            loggerFactory);

        var release = await client.GetReleaseAsync(releaseId, CancellationToken.None);

        Assert.NotNull(release);
        Assert.Equal(new DateOnly(2020, 1, 1), release.ReleaseDate);
        Assert.False(release.CoverAvailable);
        Assert.Equal("/images/covers/album-cover.svg", release.CoverUrl);
        Assert.Collection(
            release.Tracks,
            track =>
            {
                Assert.Equal(1, track.Position);
                Assert.Equal("Ouverture", track.Title);
                Assert.Equal(180000, track.DurationMilliseconds);
            },
            track =>
            {
                Assert.Equal(2, track.Position);
                Assert.Equal("Retour", track.Title);
                Assert.Null(track.DurationMilliseconds);
            });
    }

    [Fact]
    public async Task Request_gate_waits_at_least_one_second_between_external_requests()
    {
        using var gate = new MusicBrainzRequestGate();
        await gate.SendAsync(
            _ => Task.FromResult(true),
            CancellationToken.None);
        var stopwatch = Stopwatch.StartNew();

        await gate.SendAsync(
            _ => Task.FromResult(true),
            CancellationToken.None);

        Assert.True(stopwatch.Elapsed >= TimeSpan.FromMilliseconds(900));
    }

    private static MusicBrainzClient CreateClient(
        StubHandler musicBrainzHandler,
        StubHandler coverArtHandler,
        IMemoryCache cache,
        MusicBrainzRequestGate gate,
        ILoggerFactory loggerFactory)
    {
        var musicBrainzClient = new HttpClient(musicBrainzHandler)
        {
            BaseAddress = new Uri("https://musicbrainz.org/ws/2/")
        };
        var coverArtClient = new HttpClient(coverArtHandler)
        {
            BaseAddress = new Uri("https://coverartarchive.org/")
        };

        return new MusicBrainzClient(
            musicBrainzClient,
            new StubHttpClientFactory(coverArtClient),
            cache,
            gate,
            loggerFactory.CreateLogger<MusicBrainzClient>());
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

    private sealed class StubHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }
}
