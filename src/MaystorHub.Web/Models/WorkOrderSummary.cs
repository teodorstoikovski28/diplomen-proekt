namespace MaystorHub.Web.Models;

public sealed record WorkOrderSummary(
    int Id,
    string Title,
    string City,
    string MasterName,
    decimal AgreedPrice,
    int EstimatedDays,
    WorkOrderStatus Status);
