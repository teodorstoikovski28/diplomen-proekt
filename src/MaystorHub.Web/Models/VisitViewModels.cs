using System.ComponentModel.DataAnnotations;

namespace MaystorHub.Web.Models;

public sealed record VisitPageViewModel(
    VisitOrder? Order,
    IReadOnlyList<VisitSummary> Visits,
    ScheduleVisitInput Appointment,
    DateTime NowUtc);

public sealed record VisitOrder(int Id, string Title, WorkOrderStatus Status, bool IsMaster)
{
    public bool CanSchedule => IsMaster && VisitSchedule.IsActive(Status);
}

public sealed record VisitSummary(
    int Id, VisitOrder Order, DateTime StartsAtUtc, DateTime? EndsAtUtc, VisitStatus Status, string? Notes);

public sealed class ScheduleVisitInput
{
    [Display(Name = "Начало на посещението")]
    [Required(ErrorMessage = "Избери дата и час за посещението.")]
    public DateTime? StartsAtLocal { get; set; }

    [Display(Name = "Продължителност в минути")]
    [Range(15, 480, ErrorMessage = "Продължителността трябва да е от 15 до 480 минути.")]
    public int DurationMinutes { get; set; } = 60;

    [Display(Name = "Бележка")]
    [StringLength(500, ErrorMessage = "Бележката трябва да е до 500 знака.")]
    public string? Notes { get; set; }
}
