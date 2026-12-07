using System.Security.Claims;
using Albumotheque.ApiService.Services;
using Albumotheque.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Albumotheque.ApiService.Endpoints;

public static class FavoriteEndpoints
{
    public static IEndpointRouteBuilder MapFavoriteEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var favorites = endpoints.MapGroup("/api/favorites")
            .WithTags("Favorites")
            .RequireAuthorization();

        favorites.MapGet("/", GetFavorites)
            .WithName("GetFavorites")
            .WithSummary("Get the current user's favorites")
            .WithDescription("Returns only albums favorited by the authenticated Keycloak subject.")
            .Produces<IReadOnlyList<AlbumSummaryDto>>()
            .Produces(StatusCodes.Status401Unauthorized);

        favorites.MapGet("/{albumId:guid}", GetFavorite)
            .WithName("GetFavorite")
            .WithSummary("Check whether an album is a favorite")
            .Produces<FavoriteResponse>()
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        favorites.MapPost("/{albumId:guid}", AddFavorite)
            .WithName("AddFavorite")
            .WithSummary("Add an album to the current user's favorites")
            .Produces<FavoriteResponse>(StatusCodes.Status201Created)
            .Produces<FavoriteResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        favorites.MapDelete("/{albumId:guid}", RemoveFavorite)
            .WithName("RemoveFavorite")
            .WithSummary("Remove an album from the current user's favorites")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        endpoints.MapGet("/api/profile/favorites", GetFavorites)
            .WithName("GetProfileFavorites")
            .WithSummary("Get the current user's favorites for their profile")
            .RequireAuthorization()
            .Produces<IReadOnlyList<AlbumSummaryDto>>()
            .Produces(StatusCodes.Status401Unauthorized);

        return endpoints;
    }

    private static async Task<Results<Ok<IReadOnlyList<AlbumSummaryDto>>, ForbidHttpResult>> GetFavorites(
        ClaimsPrincipal user,
        IAlbumInteractionService interactionService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        var favorites = await interactionService.GetFavoritesAsync(userId, cancellationToken);
        return TypedResults.Ok(favorites);
    }

    private static async Task<Results<Ok<FavoriteResponse>, NotFound, ForbidHttpResult>> GetFavorite(
        Guid albumId,
        ClaimsPrincipal user,
        IAlbumInteractionService interactionService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        var favorite = await interactionService.GetFavoriteAsync(userId, albumId, cancellationToken);
        return favorite is null ? TypedResults.NotFound() : TypedResults.Ok(favorite);
    }

    private static async Task<Results<
        Created<FavoriteResponse>,
        Ok<FavoriteResponse>,
        NotFound,
        ForbidHttpResult>> AddFavorite(
        Guid albumId,
        ClaimsPrincipal user,
        IAlbumInteractionService interactionService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        var result = await interactionService.AddFavoriteAsync(userId, albumId, cancellationToken);
        if (result.Favorite is null)
        {
            return TypedResults.NotFound();
        }

        return result.Created
            ? TypedResults.Created($"/api/favorites/{albumId}", result.Favorite)
            : TypedResults.Ok(result.Favorite);
    }

    private static async Task<Results<NoContent, NotFound, ForbidHttpResult>> RemoveFavorite(
        Guid albumId,
        ClaimsPrincipal user,
        IAlbumInteractionService interactionService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        var removed = await interactionService.RemoveFavoriteAsync(userId, albumId, cancellationToken);
        return removed ? TypedResults.NoContent() : TypedResults.NotFound();
    }

    private static string? GetUserId(ClaimsPrincipal user)
    {
        var subject = user.FindFirst("sub")?.Value;
        return string.IsNullOrWhiteSpace(subject) ? null : subject;
    }
}
