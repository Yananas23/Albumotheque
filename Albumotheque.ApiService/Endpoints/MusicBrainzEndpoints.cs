using System.ComponentModel.DataAnnotations;
using Albumotheque.ApiService.Services;
using Albumotheque.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Albumotheque.ApiService.Endpoints;

public static class MusicBrainzEndpoints
{
    public static IEndpointRouteBuilder MapMusicBrainzEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var musicBrainz = endpoints.MapGroup("/api/admin/musicbrainz")
            .WithTags("Administration - MusicBrainz")
            .RequireAuthorization("AdminOnly");

        musicBrainz.MapGet("/search", SearchReleases)
            .WithName("SearchMusicBrainzReleases")
            .WithSummary("Search MusicBrainz releases for an administrator")
            .Produces<IReadOnlyList<MusicBrainzReleaseDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        musicBrainz.MapGet("/releases/{musicBrainzId:guid}", GetRelease)
            .WithName("GetMusicBrainzRelease")
            .WithSummary("Get release details, tracks, and available cover art")
            .Produces<MusicBrainzReleaseDto>()
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        musicBrainz.MapPost("/import", ImportRelease)
            .WithName("ImportMusicBrainzRelease")
            .WithSummary("Import a release into the local catalogue")
            .Produces<MusicBrainzImportResultDto>(StatusCodes.Status201Created)
            .Produces<MusicBrainzImportResultDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        musicBrainz.MapPost("/suggestions/{suggestionId:guid}/import", ImportSuggestion)
            .WithName("ImportMusicBrainzReleaseForSuggestion")
            .WithSummary("Import a release and accept its pending suggestion atomically")
            .Produces<MusicBrainzImportResultDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }

    private static async Task<IResult> SearchReleases(
        string? title,
        string? artist,
        IMusicBrainzImportService musicBrainzService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(title)] = ["Le titre est obligatoire et ne peut pas dépasser 200 caractères."]
            });
        }

        if (artist?.Length > 160)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(artist)] = ["L’artiste ne peut pas dépasser 160 caractères."]
            });
        }

        try
        {
            var results = await musicBrainzService.SearchReleasesAsync(
                title.Trim(),
                artist?.Trim(),
                cancellationToken);
            return TypedResults.Ok(results);
        }
        catch (MusicBrainzUnavailableException exception)
        {
            return ExternalServiceUnavailable(exception);
        }
    }

    private static async Task<IResult> GetRelease(
        Guid musicBrainzId,
        IMusicBrainzImportService musicBrainzService,
        CancellationToken cancellationToken)
    {
        try
        {
            var release = await musicBrainzService.GetReleaseAsync(
                musicBrainzId,
                cancellationToken);
            return release is null ? TypedResults.NotFound() : TypedResults.Ok(release);
        }
        catch (MusicBrainzUnavailableException exception)
        {
            return ExternalServiceUnavailable(exception);
        }
    }

    private static async Task<IResult> ImportRelease(
        ImportMusicBrainzReleaseRequest request,
        IMusicBrainzImportService musicBrainzService,
        CancellationToken cancellationToken)
    {
        var validation = ValidateImportRequest(request);
        if (validation is not null)
        {
            return validation;
        }

        try
        {
            var result = await musicBrainzService.ImportReleaseAsync(request, cancellationToken);
            if (result is null)
            {
                return TypedResults.NotFound();
            }

            return result.AlreadyPresent
                ? TypedResults.Ok(result)
                : TypedResults.Created($"/api/albums/{result.AlbumId}", result);
        }
        catch (MusicBrainzImportValidationException exception)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["import"] = [exception.Message]
            });
        }
        catch (MusicBrainzUnavailableException exception)
        {
            return ExternalServiceUnavailable(exception);
        }
    }

    private static async Task<IResult> ImportSuggestion(
        Guid suggestionId,
        ImportMusicBrainzReleaseRequest request,
        IMusicBrainzImportService musicBrainzService,
        CancellationToken cancellationToken)
    {
        var validation = ValidateImportRequest(request);
        if (validation is not null)
        {
            return validation;
        }

        try
        {
            var result = await musicBrainzService.ImportSuggestionAsync(
                suggestionId,
                request,
                cancellationToken);
            return result.Status switch
            {
                MusicBrainzSuggestionImportStatus.SuggestionNotFound => TypedResults.NotFound(),
                MusicBrainzSuggestionImportStatus.ReleaseNotFound => TypedResults.NotFound(),
                MusicBrainzSuggestionImportStatus.AlreadyProcessed => TypedResults.Conflict(
                    new ProblemDetails
                    {
                        Title = "Suggestion déjà traitée",
                        Detail = "Cette suggestion ne peut être traitée qu’une seule fois.",
                        Status = StatusCodes.Status409Conflict
                    }),
                MusicBrainzSuggestionImportStatus.Imported => TypedResults.Ok(result.ImportResult),
                _ => throw new InvalidOperationException("Unknown MusicBrainz suggestion import result.")
            };
        }
        catch (MusicBrainzImportValidationException exception)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["import"] = [exception.Message]
            });
        }
        catch (MusicBrainzUnavailableException exception)
        {
            return ExternalServiceUnavailable(exception);
        }
    }

    private static IResult? ValidateImportRequest(ImportMusicBrainzReleaseRequest request)
    {
        var validationResults = new List<ValidationResult>();
        if (!Validator.TryValidateObject(
                request,
                new ValidationContext(request),
                validationResults,
                validateAllProperties: true))
        {
            return TypedResults.ValidationProblem(validationResults
                .SelectMany(result => result.MemberNames.DefaultIfEmpty("request")
                    .Select(member => (member, result.ErrorMessage ?? "Valeur invalide.")))
                .GroupBy(item => item.member)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(item => item.Item2).ToArray()));
        }

        if (request.MusicBrainzId == Guid.Empty)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.MusicBrainzId)] = ["L’identifiant MusicBrainz est obligatoire."]
            });
        }

        if (!string.IsNullOrWhiteSpace(request.CoverUrl)
            && !IsSafeCoverUrl(request.CoverUrl))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.CoverUrl)] = ["La pochette doit être une URL HTTP(S) ou un chemin local."]
            });
        }

        return null;
    }

    private static bool IsSafeCoverUrl(string value) =>
        value.StartsWith("/images/", StringComparison.Ordinal)
        || Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static IResult ExternalServiceUnavailable(Exception exception) =>
        TypedResults.Problem(
            title: "MusicBrainz indisponible",
            detail: exception.Message,
            statusCode: StatusCodes.Status503ServiceUnavailable);
}
