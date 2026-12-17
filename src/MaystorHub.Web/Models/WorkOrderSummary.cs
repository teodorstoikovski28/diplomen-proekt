namespace MaystorHub.Web.Models;

public sealed record WorkOrderSummary(
    int Id,
    string Title,
    string City,
    string MasterName,
    decimal AgreedPrice,
    int EstimatedDays,
    WorkOrderStatus Status)
{
    public string StatusLabel => Status switch
    {
        WorkOrderStatus.Confirmed => "Потвърдена",
        WorkOrderStatus.InProgress => "В изпълнение",
        WorkOrderStatus.Completed => "Завършена",
        WorkOrderStatus.Cancelled => "Отменена",
        WorkOrderStatus.Disputed => "Оспорена",
        _ => "Неизвестен статус"
    };
}
