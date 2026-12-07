using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Albumotheque.Contracts;
using Microsoft.Extensions.Caching.Memory;

namespace Albumotheque.ApiService.Services;

public interface IITunesMusicClient
{
    Task<IReadOnlyList<ITunesAlbumDto>> SearchAlbumsAsync(
        string? title,
        string? artist,
        CancellationToken cancellationToken);

    Task<ITunesAlbumDto?> GetAlbumAsync(
        long collectionId,
        CancellationToken cancellationToken);
}

public sealed class ITunesMusicClient(
    HttpClient httpClient,
    IMemoryCache cache,
    ITunesRequestGate requestGate,
    ILogger<ITunesMusicClient> logger) : IITunesMusicClient
{
    private const string FallbackCoverUrl = "/images/covers/album-cover.svg";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<ITunesAlbumDto>> SearchAlbumsAsync(
        string? title,
        string? artist,
        CancellationToken cancellationToken)
    {
        var term = string.Join(' ', new[] { title?.Trim(), artist?.Trim() }
            .Where(value => !string.IsNullOrWhiteSpace(value)));
        var cacheKey = $"itunes-search:{term.ToUpperInvariant()}";
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<ITunesAlbumDto>? cached)
            && cached is not null)
        {
            return cached;
        }

        var url = $"search?term={Uri.EscapeDataString(term)}&entity=album&limit=10&country=fr";
        var response = await GetJsonAsync<SearchResponse>(url, cancellationToken);
        IReadOnlyList<ITunesAlbumDto> albums = (response.Results ?? [])
            .Where(result => result.CollectionId > 0)
            .Select(result => ToDto(result, [], alreadyImported: false))
            .ToArray();
        cache.Set(cacheKey, albums, TimeSpan.FromMinutes(15));
        return albums;
    }

    public async Task<ITunesAlbumDto?> GetAlbumAsync(
        long collectionId,
        CancellationToken cancellationToken)
    {
        var cacheKey = $"itunes-lookup:{collectionId}";
        if (cache.TryGetValue(cacheKey, out ITunesAlbumDto? cached))
        {
            return cached;
        }

        var response = await GetJsonAsync<SearchResponse>(
            $"lookup?id={collectionId.ToString(CultureInfo.InvariantCulture)}&entity=song",
            cancellationToken);
        var collection = response.Results?
            .FirstOrDefault(result => result.CollectionId == collectionId);
        if (collection is null)
        {
            return null;
        }

        var tracks = (response.Results ?? [])
            .Where(result => result.WrapperType == "track" && result.TrackId > 0)
            .Select((result, index) => new AlbumTrackDto(
                result.DiscNumber > 0 ? result.DiscNumber : 1,
                result.TrackNumber > 0 ? result.TrackNumber : index + 1,
                string.IsNullOrWhiteSpace(result.TrackName) ? "Titre inconnu" : result.TrackName,
                result.TrackTimeMillis is >= 0 ? result.TrackTimeMillis : null))
            .ToArray();
        var album = ToDto(collection, tracks, alreadyImported: false);
        cache.Set(cacheKey, album, TimeSpan.FromHours(6));
        return album;
    }

    private async Task<T> GetJsonAsync<T>(string relativeUrl, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await requestGate.SendAsync(
                token => httpClient.GetAsync(relativeUrl, token),
                cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Activator.CreateInstance<T>();
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "iTunes Search API returned HTTP {StatusCode} for {RelativeUrl}.",
                    (int)response.StatusCode,
                    relativeUrl);
                throw new ITunesUnavailableException(
                    $"iTunes a répondu avec le statut {(int)response.StatusCode}.");
            }

            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
                ?? throw new ITunesUnavailableException("iTunes a renvoyé une réponse JSON vide.");
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "iTunes request failed for {RelativeUrl}.", relativeUrl);
            throw new ITunesUnavailableException("iTunes est momentanément indisponible.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "iTunes request timed out for {RelativeUrl}.", relativeUrl);
            throw new ITunesUnavailableException("La requête iTunes a dépassé le délai autorisé.", exception);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "iTunes returned invalid JSON for {RelativeUrl}.", relativeUrl);
            throw new ITunesUnavailableException("La réponse iTunes est invalide.", exception);
        }
    }

    private static ITunesAlbumDto ToDto(
        ITunesResult result,
        IReadOnlyList<AlbumTrackDto> tracks,
        bool alreadyImported)
    {
        var coverUrl = IsAppleArtworkUrl(result.ArtworkUrl100)
            ? result.ArtworkUrl100!
            : FallbackCoverUrl;
        var storeUrl = IsAppleStoreUrl(result.CollectionViewUrl)
            ? result.CollectionViewUrl
            : null;

        return new ITunesAlbumDto(
            result.CollectionId,
            result.ArtistId > 0 ? result.ArtistId : null,
            string.IsNullOrWhiteSpace(result.CollectionName) ? "Titre inconnu" : result.CollectionName,
            string.IsNullOrWhiteSpace(result.ArtistName) ? "Artiste inconnu" : result.ArtistName,
            ParseDate(result.ReleaseDate),
            string.IsNullOrWhiteSpace(result.PrimaryGenreName) ? "Autres" : result.PrimaryGenreName,
            coverUrl,
            coverUrl != FallbackCoverUrl,
            storeUrl,
            result.TrackCount > 0 ? result.TrackCount : null,
            alreadyImported,
            tracks);
    }

    private static DateOnly? ParseDate(string? value) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var parsed)
            ? DateOnly.FromDateTime(parsed.UtcDateTime)
            : null;

    private static bool IsAppleArtworkUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.EndsWith(".mzstatic.com", StringComparison.OrdinalIgnoreCase);

    private static bool IsAppleStoreUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && (uri.Host.Equals("itunes.apple.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".itunes.apple.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("music.apple.com", StringComparison.OrdinalIgnoreCase));

    private sealed class SearchResponse
    {
        [JsonPropertyName("results")]
        public List<ITunesResult>? Results { get; set; }
    }

    private sealed class ITunesResult
    {
        [JsonPropertyName("wrapperType")]
        public string? WrapperType { get; set; }

        [JsonPropertyName("collectionId")]
        public long CollectionId { get; set; }

        [JsonPropertyName("artistId")]
        public long ArtistId { get; set; }

        [JsonPropertyName("trackId")]
        public long TrackId { get; set; }

        [JsonPropertyName("collectionName")]
        public string? CollectionName { get; set; }

        [JsonPropertyName("artistName")]
        public string? ArtistName { get; set; }

        [JsonPropertyName("releaseDate")]
        public string? ReleaseDate { get; set; }

        [JsonPropertyName("primaryGenreName")]
        public string? PrimaryGenreName { get; set; }

        [JsonPropertyName("artworkUrl100")]
        public string? ArtworkUrl100 { get; set; }

        [JsonPropertyName("collectionViewUrl")]
        public string? CollectionViewUrl { get; set; }

        [JsonPropertyName("trackCount")]
        public int TrackCount { get; set; }

        [JsonPropertyName("trackName")]
        public string? TrackName { get; set; }

        [JsonPropertyName("trackNumber")]
        public int TrackNumber { get; set; }

        [JsonPropertyName("discNumber")]
        public int DiscNumber { get; set; }

        [JsonPropertyName("trackTimeMillis")]
        public int? TrackTimeMillis { get; set; }
    }
}

public sealed class ITunesUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
