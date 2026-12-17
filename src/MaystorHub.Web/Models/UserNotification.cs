namespace MaystorHub.Web.Models;

public enum NotificationKind { OfferReceived, OrderMessageReceived, VisitConfirmed, WorkOrderCompleted }

public sealed class UserNotification
{
    public long Id { get; set; }
    public required string RecipientUserId { get; init; }
    public required NotificationKind Kind { get; init; }
    public required int TargetId { get; init; }
    public required string Subject { get; init; }
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
    public DateTime? ReadAtUtc { get; set; }
}
