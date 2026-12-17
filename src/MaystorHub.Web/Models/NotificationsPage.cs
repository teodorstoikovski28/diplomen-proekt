namespace MaystorHub.Web.Models;

public sealed record NotificationsPage(
    IReadOnlyList<UserNotification> Items,
    long? Before,
    long? OlderThan);
