using System.ComponentModel.DataAnnotations;

namespace MaystorHub.Web.Models;

public sealed record WorkOrderDetailsViewModel(
    WorkOrderSummary Order,
    IReadOnlyList<OrderMessage> Messages,
    SendOrderMessageInput Message);

public sealed record OrderMessage(string Body, DateTime SentAtUtc, bool IsOwnMessage);

public sealed class SendOrderMessageInput
{
    [Display(Name = "Съобщение")]
    [Required(ErrorMessage = "Напиши съобщение.")]
    [StringLength(2000, ErrorMessage = "Съобщението трябва да е до 2000 знака.")]
    public string Body { get; set; } = string.Empty;
}
