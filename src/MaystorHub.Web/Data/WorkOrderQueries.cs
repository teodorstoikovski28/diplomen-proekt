using MaystorHub.Web.Models;

namespace MaystorHub.Web.Data;

public static class WorkOrderQueries
{
    public static IQueryable<WorkOrder> ForParticipant(this IQueryable<WorkOrder> orders, string userId) =>
        orders.Where(order => order.ServiceRequest!.ClientUserId == userId
            || order.ServiceOffer!.MasterProfile!.UserId == userId);

    public static IQueryable<WorkOrderSummary> ToSummaries(this IQueryable<WorkOrder> orders) =>
        orders.Select(order => new WorkOrderSummary(
            order.Id,
            order.ServiceRequest!.Title,
            order.ServiceRequest.City,
            order.ServiceOffer!.MasterProfile!.DisplayName,
            order.AgreedPrice,
            order.ServiceOffer.EstimatedDays,
            order.Status));
}
