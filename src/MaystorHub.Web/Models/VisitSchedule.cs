namespace MaystorHub.Web.Models;

public static class VisitSchedule
{
    public static bool IsActive(WorkOrderStatus status) =>
        status is WorkOrderStatus.Confirmed or WorkOrderStatus.InProgress;

    public static IReadOnlyList<VisitStatus> AvailableActions(
        WorkOrderStatus orderStatus, VisitStatus visitStatus, bool isMaster, DateTime startsAtUtc, DateTime nowUtc)
    {
        if (!IsActive(orderStatus))
        {
            return [];
        }

        return visitStatus switch
        {
            VisitStatus.Proposed when !isMaster && startsAtUtc > nowUtc => [VisitStatus.Confirmed, VisitStatus.Cancelled],
            VisitStatus.Proposed => [VisitStatus.Cancelled],
            VisitStatus.Confirmed when isMaster && startsAtUtc <= nowUtc =>
                [VisitStatus.Completed, VisitStatus.Delayed, VisitStatus.Cancelled],
            VisitStatus.Delayed when isMaster && startsAtUtc <= nowUtc => [VisitStatus.Completed, VisitStatus.Cancelled],
            VisitStatus.Confirmed or VisitStatus.Delayed => [VisitStatus.Cancelled],
            _ => []
        };
    }
}
