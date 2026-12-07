using System.ComponentModel.DataAnnotations;
using Albumotheque.ApiService.Services;
using Albumotheque.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Albumotheque.ApiService.Endpoints;

public static class ITunesEndpoints
{
    public static IEndpointRouteBuilder MapITunesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var iTunes = endpoints.MapGroup("/api/admin/itunes")
            .WithTags("Administration - iTunes")
            .RequireAuthorization("AdminOnly");

        iTunes.MapGet("/search", SearchAlbums)
            .WithName("SearchITunesAlbums")
            .WithSummary("Search iTunes albums for an administrator")
            .Produces<IReadOnlyList<ITunesAlbumDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        iTunes.MapGet("/albums/{collectionId:long}", GetAlbum)
            .WithName("GetITunesAlbum")
            .WithSummary("Get iTunes album metadata and tracks")
            .Produces<ITunesAlbumDto>()
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        iTunes.MapPost("/import", ImportAlbum)
            .WithName("ImportITunesAlbum")
            .WithSummary("Import an iTunes album into the local catalogue")
            .Produces<ITunesImportResultDto>(StatusCodes.Status201Created)
            .Produces<ITunesImportResultDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        iTunes.MapPost("/suggestions/{suggestionId:guid}/import", ImportSuggestion)
            .WithName("ImportITunesAlbumForSuggestion")
            .WithSummary("Import an iTunes album and accept its pending suggestion atomically")
            .Produces<ITunesImportResultDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }

    private static async Task<IResult> SearchAlbums(
        string? title,
        string? artist,
        IITunesImportService importService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist))
        {
            return InvalidField("query", "Renseignez un titre ou un nom d’artiste.");
        }

        if (title?.Length > 200)
        {
            return InvalidField(nameof(title), "Le titre ne peut pas dépasser 200 caractères.");
        }

        if (artist?.Length > 160)
        {
            return InvalidField(nameof(artist), "L’artiste ne peut pas dépasser 160 caractères.");
        }

        try
        {
            return TypedResults.Ok(await importService.SearchAlbumsAsync(
                title?.Trim(),
                artist?.Trim(),
                cancellationToken));
        }
        catch (ITunesUnavailableException exception)
        {
            return ServiceUnavailable(exception);
        }
    }

    private static async Task<IResult> GetAlbum(
        long collectionId,
        IITunesImportService importService,
        CancellationToken cancellationToken)
    {
        if (collectionId <= 0)
        {
            return InvalidField(nameof(collectionId), "L’identifiant iTunes doit être positif.");
        }

        try
        {
            var album = await importService.GetAlbumAsync(collectionId, cancellationToken);
            return album is null ? TypedResults.NotFound() : TypedResults.Ok(album);
        }
        catch (ITunesUnavailableException exception)
        {
            return ServiceUnavailable(exception);
        }
    }

    private static async Task<IResult> ImportAlbum(
        ImportITunesAlbumRequest request,
        IITunesImportService importService,
        CancellationToken cancellationToken)
    {
        var validation = ValidateRequest(request);
        if (validation is not null)
        {
            return validation;
        }

        try
        {
            var result = await importService.ImportAlbumAsync(request, cancellationToken);
            if (result is null)
            {
                return TypedResults.NotFound();
            }

            return result.AlreadyPresent
                ? TypedResults.Ok(result)
                : TypedResults.Created($"/api/albums/{result.AlbumId}", result);
        }
        catch (ITunesImportValidationException exception)
        {
            return InvalidField("import", exception.Message);
        }
        catch (ITunesUnavailableException exception)
        {
            return ServiceUnavailable(exception);
        }
    }

    private static async Task<IResult> ImportSuggestion(
        Guid suggestionId,
        ImportITunesAlbumRequest request,
        IITunesImportService importService,
        CancellationToken cancellationToken)
    {
        var validation = ValidateRequest(request);
        if (validation is not null)
        {
            return validation;
        }

        try
        {
            var result = await importService.ImportSuggestionAsync(
                suggestionId,
                request,
                cancellationToken);
            return result.Status switch
            {
                ITunesSuggestionImportStatus.SuggestionNotFound
                    or ITunesSuggestionImportStatus.AlbumNotFound => TypedResults.NotFound(),
                ITunesSuggestionImportStatus.AlreadyProcessed => TypedResults.Conflict(
                    new ProblemDetails
                    {
                        Title = "Suggestion déjà traitée",
                        Detail = "Cette suggestion ne peut être traitée qu’une seule fois.",
                        Status = StatusCodes.Status409Conflict
                    }),
                ITunesSuggestionImportStatus.Imported => TypedResults.Ok(result.ImportResult),
                _ => throw new InvalidOperationException("Unknown iTunes suggestion import result.")
            };
        }
        catch (ITunesImportValidationException exception)
        {
            return InvalidField("import", exception.Message);
        }
        catch (ITunesUnavailableException exception)
        {
            return ServiceUnavailable(exception);
        }
    }

    private static IResult? ValidateRequest(ImportITunesAlbumRequest request)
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
                .ToDictionary(group => group.Key, group => group.Select(item => item.Item2).ToArray()));
        }

        if (request.CollectionId <= 0)
        {
            return InvalidField(nameof(request.CollectionId), "L’identifiant iTunes doit être positif.");
        }

        if (request.CoverUrl is not null
            && request.CoverUrl != "/images/covers/album-cover.svg"
            && !IsAppleArtworkUrl(request.CoverUrl))
        {
            return InvalidField(
                nameof(request.CoverUrl),
                "La pochette doit provenir du CDN Apple ou utiliser l’image locale de remplacement.");
        }

        if (request.AppleStoreUrl is not null && !IsAppleStoreUrl(request.AppleStoreUrl))
        {
            return InvalidField(nameof(request.AppleStoreUrl), "Le lien doit pointer vers Apple Music ou iTunes.");
        }

        return null;
    }

    private static bool IsAppleArtworkUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.EndsWith(".mzstatic.com", StringComparison.OrdinalIgnoreCase);

    private static bool IsAppleStoreUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && (uri.Host.Equals("itunes.apple.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".itunes.apple.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("music.apple.com", StringComparison.OrdinalIgnoreCase));

    private static IResult InvalidField(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    private static IResult ServiceUnavailable(Exception exception) =>
        TypedResults.Problem(
            title: "iTunes indisponible",
            detail: exception.Message,
            statusCode: StatusCodes.Status503ServiceUnavailable);
}
