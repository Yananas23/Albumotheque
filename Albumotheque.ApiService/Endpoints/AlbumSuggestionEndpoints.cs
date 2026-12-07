using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Albumotheque.ApiService.Services;
using Albumotheque.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Albumotheque.ApiService.Endpoints;

public static class AlbumSuggestionEndpoints
{
    public static IEndpointRouteBuilder MapAlbumSuggestionEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var suggestions = endpoints.MapGroup("/api/profile/suggestions")
            .WithTags("Album suggestions")
            .RequireAuthorization();

        suggestions.MapGet("/", GetMine)
            .WithName("GetMyAlbumSuggestions")
            .WithSummary("Get album suggestions submitted by the current user")
            .Produces<IReadOnlyList<AlbumSuggestionDto>>()
            .Produces(StatusCodes.Status401Unauthorized);

        suggestions.MapPost("/", Create)
            .WithName("CreateAlbumSuggestion")
            .WithSummary("Suggest an album for the library")
            .Produces<AlbumSuggestionDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        return endpoints;
    }

    private static async Task<Results<Ok<IReadOnlyList<AlbumSuggestionDto>>, ForbidHttpResult>> GetMine(
        ClaimsPrincipal user,
        IAlbumSuggestionService suggestionService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        var suggestions = await suggestionService.GetMineAsync(userId, cancellationToken);
        return TypedResults.Ok(suggestions);
    }

    private static async Task<IResult> Create(
        ClaimsPrincipal user,
        CreateAlbumSuggestionRequest request,
        IAlbumSuggestionService suggestionService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        var validationErrors = Validate(request);
        if (validationErrors.Count > 0)
        {
            return TypedResults.ValidationProblem(validationErrors);
        }

        var suggestion = await suggestionService.CreateAsync(userId, request, cancellationToken);
        return TypedResults.Created($"/api/profile/suggestions/{suggestion.Id}", suggestion);
    }

    private static Dictionary<string, string[]> Validate(CreateAlbumSuggestionRequest request)
    {
        var validationResults = new List<ValidationResult>();
        Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true);
        var errors = validationResults
            .SelectMany(result => result.MemberNames.Select(member => (Member: member, result.ErrorMessage)))
            .GroupBy(error => error.Member)
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.ErrorMessage ?? "La valeur fournie est invalide.").ToArray());

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            errors[nameof(request.Title)] = ["Le titre de l’album est obligatoire."];
        }

        if (string.IsNullOrWhiteSpace(request.ArtistName))
        {
            errors[nameof(request.ArtistName)] = ["Le nom de l’artiste est obligatoire."];
        }

        if (request.ReleaseDate == default)
        {
            errors[nameof(request.ReleaseDate)] = ["La date de sortie est obligatoire."];
        }

        if (!IsValidCoverUrl(request.CoverUrl))
        {
            errors[nameof(request.CoverUrl)] = ["L’URL de la pochette doit être une adresse HTTP ou HTTPS valide."];
        }

        if (request.GenreName is { Length: > 80 })
        {
            errors[nameof(request.GenreName)] = ["Le genre ne peut pas dépasser 80 caractères."];
        }

        if (request.Description is { Length: > 4000 })
        {
            errors[nameof(request.Description)] = ["La description ne peut pas dépasser 4000 caractères."];
        }

        return errors;
    }

    private static bool IsValidCoverUrl(string coverUrl) =>
        Uri.TryCreate(coverUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static string? GetUserId(ClaimsPrincipal user)
    {
        var subject = user.FindFirst("sub")?.Value;
        return string.IsNullOrWhiteSpace(subject) ? null : subject;
    }
}
