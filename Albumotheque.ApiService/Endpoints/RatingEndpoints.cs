using System.Security.Claims;
using Albumotheque.ApiService.Services;
using Albumotheque.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Albumotheque.ApiService.Endpoints;

public static class RatingEndpoints
{
    public static IEndpointRouteBuilder MapRatingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var ratings = endpoints.MapGroup("/api/albums/{albumId:guid}/ratings")
            .WithTags("Ratings");

        ratings.MapGet("/", GetRatingSummary)
            .WithName("GetAlbumRatingSummary")
            .WithSummary("Get an album's average rating and rating count")
            .AllowAnonymous()
            .Produces<RatingSummaryResponse>()
            .Produces(StatusCodes.Status404NotFound);

        ratings.MapGet("/me", GetMyRating)
            .WithName("GetMyAlbumRating")
            .WithSummary("Get the current user's rating for an album")
            .RequireAuthorization()
            .Produces<MyRatingResponse>()
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        ratings.MapPost("/", PostRating)
            .WithName("CreateOrReplaceAlbumRating")
            .WithSummary("Create or replace the current user's rating")
            .RequireAuthorization()
            .Produces<RatingResponse>(StatusCodes.Status200OK)
            .Produces<RatingResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        ratings.MapPut("/", PutRating)
            .WithName("UpdateAlbumRating")
            .WithSummary("Set the current user's rating for an album")
            .RequireAuthorization()
            .Produces<RatingResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        endpoints.MapGet("/api/profile/ratings", GetProfileRatings)
            .WithName("GetProfileRatings")
            .WithSummary("Get ratings submitted by the current user")
            .RequireAuthorization()
            .Produces<IReadOnlyList<ProfileRatingDto>>()
            .Produces(StatusCodes.Status401Unauthorized);

        return endpoints;
    }

    private static async Task<Results<Ok<RatingSummaryResponse>, NotFound>> GetRatingSummary(
        Guid albumId,
        IAlbumInteractionService interactionService,
        CancellationToken cancellationToken)
    {
        var summary = await interactionService.GetRatingSummaryAsync(albumId, cancellationToken);
        return summary is null ? TypedResults.NotFound() : TypedResults.Ok(summary);
    }

    private static async Task<Results<Ok<MyRatingResponse>, NotFound, ForbidHttpResult>> GetMyRating(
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

        var rating = await interactionService.GetMyRatingAsync(userId, albumId, cancellationToken);
        return rating is null ? TypedResults.NotFound() : TypedResults.Ok(rating);
    }

    private static Task<IResult> PostRating(
        Guid albumId,
        ClaimsPrincipal user,
        RateAlbumRequest request,
        IAlbumInteractionService interactionService,
        CancellationToken cancellationToken) =>
        SaveRatingAsync(albumId, user, request, interactionService, true, cancellationToken);

    private static Task<IResult> PutRating(
        Guid albumId,
        ClaimsPrincipal user,
        RateAlbumRequest request,
        IAlbumInteractionService interactionService,
        CancellationToken cancellationToken) =>
        SaveRatingAsync(albumId, user, request, interactionService, false, cancellationToken);

    private static async Task<Results<Ok<IReadOnlyList<ProfileRatingDto>>, ForbidHttpResult>> GetProfileRatings(
        ClaimsPrincipal user,
        IAlbumInteractionService interactionService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        var ratings = await interactionService.GetProfileRatingsAsync(userId, cancellationToken);
        return TypedResults.Ok(ratings);
    }

    private static async Task<IResult> SaveRatingAsync(
        Guid albumId,
        ClaimsPrincipal user,
        RateAlbumRequest request,
        IAlbumInteractionService interactionService,
        bool returnCreated,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        if (request.Value is < 1 or > 5)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.Value)] = ["A rating must be between 1 and 5."]
            });
        }

        var result = await interactionService.SaveRatingAsync(
            userId,
            albumId,
            request.Value,
            cancellationToken);
        if (result is null)
        {
            return TypedResults.NotFound();
        }

        if (returnCreated && result.Created)
        {
            return TypedResults.Created($"/api/albums/{albumId}/ratings/me", result.Rating);
        }

        return TypedResults.Ok(result.Rating);
    }

    private static string? GetUserId(ClaimsPrincipal user)
    {
        var subject = user.FindFirst("sub")?.Value;
        return string.IsNullOrWhiteSpace(subject) ? null : subject;
    }
}
