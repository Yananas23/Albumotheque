namespace Albumotheque.Core.Entities;

public sealed class CommentReport
{
    public Guid Id { get; set; }
    public Guid CommentId { get; set; }
    public Comment Comment { get; set; } = null!;
    public required string ReporterUserId { get; set; }
    public required string Reason { get; set; }
    public string? Description { get; set; }
    public CommentReportStatus Status { get; set; } = CommentReportStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewedBy { get; set; }
}
