using System.ComponentModel.DataAnnotations;

namespace MaystorHub.Web.Models;

public sealed record WorkOrderDetailsViewModel(
    WorkOrderSummary Order,
    IReadOnlyList<OrderMessage> Messages,
    SendOrderMessageInput Message,
    bool IsMaster,
    DateTime? CompletedAtUtc,
    OrderReview? Review,
    CreateOrderReviewInput ReviewInput)
{
    public bool CanComplete => IsMaster && Order.Status is WorkOrderStatus.Confirmed or WorkOrderStatus.InProgress;
    public bool CanReview => !IsMaster && Order.Status == WorkOrderStatus.Completed && Review is null;
}

public sealed record OrderMessage(string Body, DateTime SentAtUtc, bool IsOwnMessage);
public sealed record OrderReview(int Rating, string? Comment);

public sealed class CreateOrderReviewInput
{
    [Display(Name = "Оценка")]
    [Required(ErrorMessage = "Избери оценка.")]
    [Range(1, 5, ErrorMessage = "Оценката трябва да е от 1 до 5.")]
    public int? Rating { get; set; }

    [Display(Name = "Коментар")]
    [StringLength(1000, ErrorMessage = "Коментарът трябва да е до 1000 знака.")]
    public string? Comment { get; set; }
}

public sealed class SendOrderMessageInput
{
    [Display(Name = "Съобщение")]
    [Required(ErrorMessage = "Напиши съобщение.")]
    [StringLength(2000, ErrorMessage = "Съобщението трябва да е до 2000 знака.")]
    public string Body { get; set; } = string.Empty;
}
