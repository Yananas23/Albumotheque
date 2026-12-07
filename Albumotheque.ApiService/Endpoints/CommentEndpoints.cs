using System.Security.Claims;
using Albumotheque.ApiService.Services;
using Albumotheque.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Albumotheque.ApiService.Endpoints;

public static class CommentEndpoints
{
    public static IEndpointRouteBuilder MapCommentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var albumComments = endpoints.MapGroup("/api/albums/{albumId:guid}/comments")
            .WithTags("Comments");

        albumComments.MapGet("/", GetAlbumComments)
            .WithName("GetAlbumComments")
            .WithSummary("Get comments for an album")
            .AllowAnonymous()
            .Produces<IReadOnlyList<CommentDto>>()
            .Produces(StatusCodes.Status404NotFound);

        albumComments.MapPost("/", AddComment)
            .WithName("AddAlbumComment")
            .WithSummary("Post a comment as the current user")
            .RequireAuthorization()
            .Produces<CommentDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapGet("/api/profile/comments", GetProfileComments)
            .WithName("GetProfileComments")
            .WithSummary("Get comments written by the current user")
            .RequireAuthorization()
            .Produces<IReadOnlyList<ProfileCommentDto>>()
            .Produces(StatusCodes.Status401Unauthorized);

        endpoints.MapGet("/api/profile/reports", GetProfileReports)
            .WithName("GetProfileCommentReports")
            .WithSummary("Get comment reports submitted by the current user")
            .RequireAuthorization()
            .Produces<IReadOnlyList<ProfileCommentReportDto>>()
            .Produces(StatusCodes.Status401Unauthorized);

        endpoints.MapPost("/api/comments/{commentId:guid}/reports", CreateReport)
            .WithName("CreateCommentReport")
            .WithSummary("Report another user's comment")
            .RequireAuthorization()
            .Produces<ProfileCommentReportDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        var comments = endpoints.MapGroup("/api/comments/{commentId:guid}")
            .WithTags("Comments")
            .RequireAuthorization();

        comments.MapPut("/", UpdateComment)
            .WithName("UpdateComment")
            .WithSummary("Update the current user's comment")
            .Produces<CommentDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        comments.MapDelete("/", DeleteComment)
            .WithName("DeleteComment")
            .WithSummary("Delete the current user's comment, or any comment as an admin")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<Results<Ok<IReadOnlyList<CommentDto>>, NotFound>> GetAlbumComments(
        Guid albumId,
        ICommentService commentService,
        CancellationToken cancellationToken)
    {
        var comments = await commentService.GetAlbumCommentsAsync(albumId, cancellationToken);
        return comments is null ? TypedResults.NotFound() : TypedResults.Ok(comments);
    }

    private static async Task<IResult> AddComment(
        Guid albumId,
        ClaimsPrincipal user,
        SaveCommentRequest request,
        ICommentService commentService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        var content = request.Content.Trim();
        if (content.Length == 0 || content.Length > 2000)
        {
            return InvalidContent();
        }

        var authorName = user.FindFirst("preferred_username")?.Value
            ?? user.FindFirst(ClaimTypes.Name)?.Value
            ?? "Membre";
        var comment = await commentService.AddCommentAsync(
            userId,
            authorName,
            albumId,
            content,
            cancellationToken);
        return comment is null
            ? TypedResults.NotFound()
            : TypedResults.Created($"/api/comments/{comment.Id}", comment);
    }

    private static async Task<Results<Ok<IReadOnlyList<ProfileCommentDto>>, ForbidHttpResult>> GetProfileComments(
        ClaimsPrincipal user,
        ICommentService commentService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        var comments = await commentService.GetProfileCommentsAsync(userId, cancellationToken);
        return TypedResults.Ok(comments);
    }

    private static async Task<IResult> GetProfileReports(
        ClaimsPrincipal user,
        ICommentReportService reportService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        return TypedResults.Ok(await reportService.GetProfileReportsAsync(userId, cancellationToken));
    }

    private static async Task<IResult> CreateReport(
        Guid commentId,
        ClaimsPrincipal user,
        CreateCommentReportRequest request,
        ICommentReportService reportService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        if (!CommentReportReasons.IsValid(request.Reason))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.Reason)] = ["Choisissez un motif de signalement valide."]
            });
        }

        if (request.Description?.Length > 1000)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.Description)] = ["Les précisions ne peuvent pas dépasser 1000 caractères."]
            });
        }

        var result = await reportService.CreateAsync(
            commentId,
            userId,
            request.Reason,
            request.Description,
            cancellationToken);
        return result.Status switch
        {
            CreateCommentReportStatus.CommentNotFound => TypedResults.NotFound(),
            CreateCommentReportStatus.OwnComment => TypedResults.Forbid(),
            CreateCommentReportStatus.AlreadyReported => TypedResults.Conflict(
                new Microsoft.AspNetCore.Mvc.ProblemDetails
                {
                    Title = "Commentaire déjà signalé",
                    Detail = "Vous avez déjà signalé ce commentaire.",
                    Status = StatusCodes.Status409Conflict
                }),
            CreateCommentReportStatus.Created => TypedResults.Created(
                "/api/profile/reports",
                result.Report!),
            _ => throw new InvalidOperationException("Unknown comment report creation status.")
        };
    }

    private static async Task<IResult> UpdateComment(
        Guid commentId,
        ClaimsPrincipal user,
        SaveCommentRequest request,
        ICommentService commentService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        var content = request.Content.Trim();
        if (content.Length == 0 || content.Length > 2000)
        {
            return InvalidContent();
        }

        var comment = await commentService.UpdateCommentAsync(
            userId,
            commentId,
            content,
            cancellationToken);
        return comment is null ? TypedResults.NotFound() : TypedResults.Ok(comment);
    }

    private static async Task<Results<NoContent, NotFound, ForbidHttpResult>> DeleteComment(
        Guid commentId,
        ClaimsPrincipal user,
        ICommentService commentService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return TypedResults.Forbid();
        }

        var deleted = await commentService.DeleteCommentAsync(
            userId,
            commentId,
            user.IsInRole("Admin"),
            cancellationToken);
        return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
    }

    private static IResult InvalidContent() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            [nameof(SaveCommentRequest.Content)] =
            ["Comment content must contain between 1 and 2000 characters."]
        });

    private static string? GetUserId(ClaimsPrincipal user)
    {
        var subject = user.FindFirst("sub")?.Value;
        return string.IsNullOrWhiteSpace(subject) ? null : subject;
    }
}
