using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Albumotheque.Contracts;
using Microsoft.Extensions.Caching.Memory;

namespace Albumotheque.ApiService.Services;

public interface IMusicBrainzClient
{
    Task<IReadOnlyList<MusicBrainzReleaseDto>> SearchReleasesAsync(
        string title,
        string? artist,
        CancellationToken cancellationToken);

    Task<MusicBrainzReleaseDto?> GetReleaseAsync(
        Guid musicBrainzId,
        CancellationToken cancellationToken);
}

public sealed class MusicBrainzClient(
    HttpClient musicBrainzHttpClient,
    IHttpClientFactory httpClientFactory,
    IMemoryCache cache,
    MusicBrainzRequestGate requestGate,
    ILogger<MusicBrainzClient> logger) : IMusicBrainzClient
{
    private const string CoverArtClientName = "CoverArtArchive";
    private const string FallbackCoverUrl = "/images/covers/album-cover.svg";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<MusicBrainzReleaseDto>> SearchReleasesAsync(
        string title,
        string? artist,
        CancellationToken cancellationToken)
    {
        var cacheKey = $"musicbrainz-search:{title.Trim()}:{artist?.Trim()}";
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<MusicBrainzReleaseDto>? cached)
            && cached is not null)
        {
            return cached;
        }

        var query = $"release:\"{EscapeLuceneValue(title)}\"";
        if (!string.IsNullOrWhiteSpace(artist))
        {
            query += $" AND artist:\"{EscapeLuceneValue(artist)}\"";
        }

        var url = $"release/?query={Uri.EscapeDataString(query)}&fmt=json&limit=10";
        var response = await GetMusicBrainzJsonAsync<ReleaseSearchResponse>(url, cancellationToken);
        var results = await Task.WhenAll((response.Releases ?? [])
            .Where(release => Guid.TryParse(release.Id, out _))
            .Select(release => CreateReleaseDtoAsync(release, includeTracks: false, cancellationToken)));
        IReadOnlyList<MusicBrainzReleaseDto> result = results;
        cache.Set(cacheKey, result, TimeSpan.FromMinutes(15));
        return result;
    }

    public async Task<MusicBrainzReleaseDto?> GetReleaseAsync(
        Guid musicBrainzId,
        CancellationToken cancellationToken)
    {
        var cacheKey = $"musicbrainz-release:{musicBrainzId:D}";
        if (cache.TryGetValue(cacheKey, out MusicBrainzReleaseDto? cached))
        {
            return cached;
        }

        ReleaseDetailsResponse response;
        try
        {
            response = await GetMusicBrainzJsonAsync<ReleaseDetailsResponse>(
                $"release/{musicBrainzId:D}?inc=artist-credits+recordings&fmt=json",
                cancellationToken);
        }
        catch (MusicBrainzReleaseNotFoundException)
        {
            return null;
        }

        var release = await CreateReleaseDtoAsync(response, includeTracks: true, cancellationToken);
        cache.Set(cacheKey, release, TimeSpan.FromHours(6));
        return release;
    }

    private async Task<T> GetMusicBrainzJsonAsync<T>(
        string relativeUrl,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await requestGate.SendAsync(
                token => musicBrainzHttpClient.GetAsync(relativeUrl, token),
                cancellationToken);
            var resourcePath = relativeUrl.Split('?', 2)[0];
            if (response.StatusCode == HttpStatusCode.NotFound
                && resourcePath.StartsWith("release/", StringComparison.Ordinal)
                && Guid.TryParse(resourcePath["release/".Length..], out _))
            {
                throw new MusicBrainzReleaseNotFoundException();
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "MusicBrainz returned HTTP {StatusCode} for {RelativeUrl}.",
                    (int)response.StatusCode,
                    relativeUrl);
                throw new MusicBrainzUnavailableException(
                    $"MusicBrainz a répondu avec le statut {(int)response.StatusCode}.");
            }

            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
                ?? throw new MusicBrainzUnavailableException(
                    "MusicBrainz a renvoyé une réponse JSON vide.");
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "MusicBrainz request failed for {RelativeUrl}.", relativeUrl);
            throw new MusicBrainzUnavailableException(
                "MusicBrainz est momentanément indisponible.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "MusicBrainz request timed out for {RelativeUrl}.", relativeUrl);
            throw new MusicBrainzUnavailableException(
                "La requête MusicBrainz a dépassé le délai autorisé.", exception);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "MusicBrainz returned invalid JSON for {RelativeUrl}.", relativeUrl);
            throw new MusicBrainzUnavailableException(
                "La réponse MusicBrainz est invalide.", exception);
        }
    }

    private async Task<MusicBrainzReleaseDto> CreateReleaseDtoAsync(
        ReleaseResponse release,
        bool includeTracks,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(release.Id, out var musicBrainzId))
        {
            throw new MusicBrainzUnavailableException(
                "La réponse MusicBrainz ne contient pas d’identifiant de sortie valide.");
        }

        var artistIds = release.ArtistCredit?
            .Select(credit => credit.Artist?.Id)
            .Where(id => Guid.TryParse(id, out _))
            .Select(id => Guid.Parse(id!))
            .Distinct()
            .Take(2)
            .ToArray() ?? [];
        var artistMusicBrainzId = artistIds.Length == 1 ? artistIds[0] : (Guid?)null;
        var (coverUrl, coverAvailable) = await GetCoverAsync(musicBrainzId, cancellationToken);
        var tracks = includeTracks
            ? MapTracks(release.Media)
            : Array.Empty<AlbumTrackDto>();

        return new MusicBrainzReleaseDto(
            musicBrainzId,
            artistMusicBrainzId,
            string.IsNullOrWhiteSpace(release.Title) ? "Titre inconnu" : release.Title,
            GetArtistName(release.ArtistCredit),
            ParseDate(release.Date),
            coverUrl,
            coverAvailable,
            AlreadyImported: false,
            tracks);
    }

    private async Task<(string CoverUrl, bool Available)> GetCoverAsync(
        Guid musicBrainzId,
        CancellationToken cancellationToken)
    {
        var cacheKey = $"cover-art:{musicBrainzId:D}";
        if (cache.TryGetValue(cacheKey, out (string CoverUrl, bool Available) cached))
        {
            return cached;
        }

        var result = await FetchCoverAsync(musicBrainzId, cancellationToken);
        cache.Set(cacheKey, result, TimeSpan.FromHours(12));
        return result;
    }

    private async Task<(string CoverUrl, bool Available)> FetchCoverAsync(
        Guid musicBrainzId,
        CancellationToken cancellationToken)
    {
        try
        {
            var client = httpClientFactory.CreateClient(CoverArtClientName);
            using var response = await client.GetAsync(
                $"release/{musicBrainzId:D}",
                cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return (FallbackCoverUrl, false);
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Cover Art Archive returned HTTP {StatusCode} for release {ReleaseId}.",
                    (int)response.StatusCode,
                    musicBrainzId);
                return (FallbackCoverUrl, false);
            }

            var coverInfo = await response.Content.ReadFromJsonAsync<CoverArtResponse>(
                JsonOptions,
                cancellationToken);
            if (coverInfo?.Images?.Any(image => image.Front) != true)
            {
                return (FallbackCoverUrl, false);
            }

            return ($"https://coverartarchive.org/release/{musicBrainzId:D}/front-250", true);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(
                exception,
                "Cover Art Archive is unavailable for release {ReleaseId}.",
                musicBrainzId);
            return (FallbackCoverUrl, false);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                exception,
                "Cover Art Archive request timed out for release {ReleaseId}.",
                musicBrainzId);
            return (FallbackCoverUrl, false);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(
                exception,
                "Cover Art Archive returned invalid JSON for release {ReleaseId}.",
                musicBrainzId);
            return (FallbackCoverUrl, false);
        }
    }

    private static AlbumTrackDto[] MapTracks(IReadOnlyList<MediaResponse>? media) =>
        media?.SelectMany((disc, discIndex) =>
                (disc.Tracks ?? [])
                    .Select((track, trackIndex) => new AlbumTrackDto(
                        disc.Position ?? discIndex + 1,
                        track.Position ?? trackIndex + 1,
                        string.IsNullOrWhiteSpace(track.Title) ? "Titre inconnu" : track.Title,
                        track.Length is >= 0 ? track.Length : null)))
            .ToArray()
        ?? [];

    private static string GetArtistName(IReadOnlyList<ArtistCreditResponse>? credits)
    {
        if (credits is null || credits.Count == 0)
        {
            return "Artiste inconnu";
        }

        var name = string.Concat(credits.Select(credit =>
            $"{credit.Name ?? credit.Artist?.Name}{credit.JoinPhrase}")).Trim();
        return string.IsNullOrWhiteSpace(name) ? "Artiste inconnu" : name;
    }

    private static DateOnly? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateOnly.TryParseExact(
                value,
                ["yyyy-MM-dd", "yyyy-MM", "yyyy"],
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date))
        {
            return date;
        }

        return null;
    }

    private static string EscapeLuceneValue(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);

    private sealed class ReleaseSearchResponse
    {
        [JsonPropertyName("releases")]
        public List<ReleaseResponse>? Releases { get; set; }
    }

    private class ReleaseResponse
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("date")]
        public string? Date { get; set; }

        [JsonPropertyName("artist-credit")]
        public List<ArtistCreditResponse>? ArtistCredit { get; set; }

        [JsonPropertyName("media")]
        public List<MediaResponse>? Media { get; set; }
    }

    private sealed class ReleaseDetailsResponse : ReleaseResponse
    {
    }

    private sealed class ArtistCreditResponse
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("joinphrase")]
        public string? JoinPhrase { get; set; }

        [JsonPropertyName("artist")]
        public ArtistResponse? Artist { get; set; }
    }

    private sealed class ArtistResponse
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }

    private sealed class MediaResponse
    {
        [JsonPropertyName("position")]
        public int? Position { get; set; }

        [JsonPropertyName("tracks")]
        public List<TrackResponse>? Tracks { get; set; }
    }

    private sealed class TrackResponse
    {
        [JsonPropertyName("position")]
        public int? Position { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("length")]
        public int? Length { get; set; }
    }

    private sealed class CoverArtResponse
    {
        [JsonPropertyName("images")]
        public List<CoverImageResponse>? Images { get; set; }
    }

    private sealed class CoverImageResponse
    {
        [JsonPropertyName("front")]
        public bool Front { get; set; }
    }
}

internal sealed class MusicBrainzReleaseNotFoundException : Exception
{
}
