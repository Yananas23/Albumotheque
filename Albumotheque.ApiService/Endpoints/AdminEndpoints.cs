using Albumotheque.ApiService.Services;
using Albumotheque.Contracts;
using Albumotheque.Core.Entities;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Albumotheque.ApiService.Endpoints;

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var admin = endpoints.MapGroup("/api/admin")
            .WithTags("Administration")
            .RequireAuthorization("AdminOnly");

        admin.MapGet("/statistics", GetStatistics)
            .WithName("GetAdminStatistics")
            .WithSummary("Get counts for the administrator dashboard")
            .Produces<AdminStatisticsDto>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        admin.MapGet("/comments", GetComments)
            .WithName("GetAdminComments")
            .WithSummary("Search and filter comments for moderation")
            .Produces<PagedResultDto<AdminCommentDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        admin.MapDelete("/comments/{commentId:guid}", DeleteComment)
            .WithName("DeleteAdminComment")
            .WithSummary("Delete any comment")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        admin.MapGet("/featured", GetFeaturedAlbums)
            .WithName("GetAdminFeaturedAlbums")
            .WithSummary("Get featured albums and their display order")
            .Produces<IReadOnlyList<FeaturedAlbumAdminDto>>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        admin.MapPost("/featured/{albumId:guid}", AddFeaturedAlbum)
            .WithName("AddFeaturedAlbum")
            .WithSummary("Feature an album on the home page")
            .Produces<FeaturedAlbumAdminDto>(StatusCodes.Status201Created)
            .Produces<FeaturedAlbumAdminDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        admin.MapDelete("/featured/{albumId:guid}", RemoveFeaturedAlbum)
            .WithName("RemoveFeaturedAlbum")
            .WithSummary("Remove an album from the featured selection")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        admin.MapGet("/suggestions", GetSuggestions)
            .WithName("GetAdminSuggestions")
            .WithSummary("List album suggestions for review")
            .Produces<IReadOnlyList<AdminAlbumSuggestionDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        admin.MapPost("/suggestions/{suggestionId:guid}/accept", AcceptSuggestion)
            .WithName("AcceptAlbumSuggestion")
            .WithSummary("Accept a pending suggestion and add the album if it is not already present")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        admin.MapPost("/suggestions/{suggestionId:guid}/reject", RejectSuggestion)
            .WithName("RejectAlbumSuggestion")
            .WithSummary("Reject a pending suggestion with optional feedback")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        return endpoints;
    }

    private static async Task<Ok<AdminStatisticsDto>> GetStatistics(
        IAdminService adminService,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await adminService.GetStatisticsAsync(cancellationToken));

    private static async Task<IResult> GetComments(
        IAdminService adminService,
        string? search,
        Guid? albumId,
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var errors = new Dictionary<string, string[]>();
        var offset = ((long)page - 1) * pageSize;
        if (page < 1 || offset > int.MaxValue)
        {
            errors[nameof(page)] = ["La page doit être supérieure à zéro."];
        }

        if (pageSize is < 1 or > 50)
        {
            errors[nameof(pageSize)] = ["Le nombre de résultats doit être compris entre 1 et 50."];
        }

        if (search?.Length > 200)
        {
            errors[nameof(search)] = ["La recherche ne peut pas dépasser 200 caractères."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var comments = await adminService.GetCommentsAsync(
            search,
            albumId,
            page,
            pageSize,
            cancellationToken);
        return TypedResults.Ok(comments);
    }

    private static async Task<Results<NoContent, NotFound>> DeleteComment(
        Guid commentId,
        IAdminService adminService,
        CancellationToken cancellationToken)
    {
        var deleted = await adminService.DeleteCommentAsync(commentId, cancellationToken);
        return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
    }

    private static async Task<Ok<IReadOnlyList<FeaturedAlbumAdminDto>>> GetFeaturedAlbums(
        IAdminService adminService,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await adminService.GetFeaturedAlbumsAsync(cancellationToken));

    private static async Task<IResult> AddFeaturedAlbum(
        Guid albumId,
        IAdminService adminService,
        CancellationToken cancellationToken)
    {
        var result = await adminService.AddFeaturedAlbumAsync(albumId, cancellationToken);
        return result.Status switch
        {
            FeaturedAlbumAddStatus.AlbumNotFound => TypedResults.NotFound(),
            FeaturedAlbumAddStatus.LimitReached => TypedResults.Problem(
                title: "Limite atteinte",
                detail: "La sélection d’accueil est limitée à cinq albums.",
                statusCode: StatusCodes.Status409Conflict),
            FeaturedAlbumAddStatus.AlreadyFeatured => TypedResults.Ok(result.FeaturedAlbum),
            FeaturedAlbumAddStatus.Added => TypedResults.Created(
                $"/api/admin/featured/{albumId}",
                result.FeaturedAlbum),
            _ => throw new InvalidOperationException("Unknown featured album result.")
        };
    }

    private static async Task<Results<NoContent, NotFound>> RemoveFeaturedAlbum(
        Guid albumId,
        IAdminService adminService,
        CancellationToken cancellationToken)
    {
        var removed = await adminService.RemoveFeaturedAlbumAsync(albumId, cancellationToken);
        return removed ? TypedResults.NoContent() : TypedResults.NotFound();
    }

    private static async Task<IResult> GetSuggestions(
        IAdminService adminService,
        string? status,
        CancellationToken cancellationToken)
    {
        AlbumSuggestionStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<AlbumSuggestionStatus>(status, ignoreCase: true, out var value)
                || !Enum.IsDefined(value))
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(status)] = ["Le statut doit être Pending, Accepted ou Rejected."]
                });
            }

            parsedStatus = value;
        }

        var suggestions = await adminService.GetSuggestionsAsync(parsedStatus, cancellationToken);
        return TypedResults.Ok(suggestions);
    }

    private static async Task<IResult> AcceptSuggestion(
        Guid suggestionId,
        IAdminService adminService,
        CancellationToken cancellationToken)
    {
        var result = await adminService.ReviewSuggestionAsync(
            suggestionId,
            accept: true,
            reason: null,
            cancellationToken);
        return result switch
        {
            SuggestionReviewResult.NotFound => TypedResults.NotFound(),
            SuggestionReviewResult.AlreadyProcessed => TypedResults.Problem(
                title: "Suggestion déjà traitée",
                detail: "Cette suggestion ne peut être traitée qu’une seule fois.",
                statusCode: StatusCodes.Status409Conflict),
            _ => TypedResults.NoContent()
        };
    }

    private static async Task<IResult> RejectSuggestion(
        Guid suggestionId,
        RejectAlbumSuggestionRequest request,
        IAdminService adminService,
        CancellationToken cancellationToken)
    {
        if (request.Reason?.Length > 1000)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.Reason)] = ["Le motif ne peut pas dépasser 1000 caractères."]
            });
        }

        var result = await adminService.ReviewSuggestionAsync(
            suggestionId,
            accept: false,
            request.Reason,
            cancellationToken);
        return result switch
        {
            SuggestionReviewResult.NotFound => TypedResults.NotFound(),
            SuggestionReviewResult.AlreadyProcessed => TypedResults.Problem(
                title: "Suggestion déjà traitée",
                detail: "Cette suggestion ne peut être traitée qu’une seule fois.",
                statusCode: StatusCodes.Status409Conflict),
            _ => TypedResults.NoContent()
        };
    }
}
