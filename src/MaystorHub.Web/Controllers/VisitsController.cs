using System.Data;
using System.Security.Claims;
using MaystorHub.Web.Data;
using MaystorHub.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MaystorHub.Web.Controllers;

[Authorize]
public sealed class VisitsController(ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        return await ShowVisitsAsync(id, userId, new ScheduleVisitInput(), cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Schedule(
        [FromRoute] int id,
        [Bind(Prefix = "Appointment")] ScheduleVisitInput appointment,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        var order = await FindOrderAsync(id, userId, cancellationToken);
        if (order is null)
        {
            return NotFound();
        }

        if (!order.CanSchedule)
        {
            return Forbid();
        }

        var nowUtc = DateTime.UtcNow;
        var startsAtUtc = appointment.StartsAtLocal is DateTime local ? SofiaTime.ToUtc(local) : null;
        if (appointment.StartsAtLocal.HasValue && startsAtUtc is null)
        {
            ModelState.AddModelError("Appointment.StartsAtLocal", "Избери еднозначен час при смяната на часовото време.");
        }
        else if (startsAtUtc <= nowUtc || startsAtUtc > nowUtc.AddYears(1))
        {
            ModelState.AddModelError("Appointment.StartsAtLocal", "Избери бъдещ час в рамките на следващата година.");
        }

        if (!ModelState.IsValid || startsAtUtc is not DateTime starts)
        {
            return await ShowVisitsAsync(id, userId, appointment, cancellationToken);
        }

        var ends = starts.AddMinutes(appointment.DurationMinutes);
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var currentOrder = await FindOrderAsync(id, userId, cancellationToken);
            if (currentOrder?.CanSchedule != true)
            {
                TempData["VisitError"] = "Статусът на поръчката вече е променен.";
                return RedirectToAction(nameof(Index), new { id });
            }

            var overlaps = await db.Visits.AnyAsync(visit =>
                visit.WorkOrder!.ServiceOffer!.MasterProfile!.UserId == userId
                && (visit.WorkOrder.Status == WorkOrderStatus.Confirmed || visit.WorkOrder.Status == WorkOrderStatus.InProgress)
                && (visit.Status == VisitStatus.Proposed || visit.Status == VisitStatus.Confirmed)
                && (visit.StartsAtUtc == starts
                    || (visit.StartsAtUtc < ends && (visit.EndsAtUtc ?? visit.StartsAtUtc) > starts)),
                cancellationToken);
            if (!overlaps)
            {
                db.Visits.Add(new Visit
                {
                    WorkOrderId = id,
                    StartsAtUtc = starts,
                    EndsAtUtc = ends,
                    Notes = appointment.Notes?.Trim()
                });
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                TempData["VisitSuccess"] = "Предложението за посещение е изпратено.";
                return RedirectToAction(nameof(Index), new { id });
            }

            ModelState.AddModelError("Appointment.StartsAtLocal", "В графика ти вече има предложено или потвърдено посещение в този час.");
        }
        catch (Exception exception) when (exception is SqlException { Number: 1205 }
            or DbUpdateException { InnerException: SqlException { Number: 1205 } })
        {
            ModelState.AddModelError("Appointment.StartsAtLocal", "Часът беше проверен едновременно. Опитай отново.");
        }

        return await ShowVisitsAsync(id, userId, appointment, cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(
        [FromRoute] int id, [FromForm] VisitStatus? status, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        var visibleVisits = VisitsForParticipant(userId);
        var visit = await ToSummaries(visibleVisits.Where(item => item.Id == id), userId)
            .SingleOrDefaultAsync(cancellationToken);
        if (visit is null)
        {
            return NotFound();
        }

        var actions = VisitSchedule.AvailableActions(
            visit.Order.Status, visit.Status, visit.Order.IsMaster, visit.StartsAtUtc, DateTime.UtcNow);
        if (status is not VisitStatus next || !actions.Contains(next))
        {
            TempData["VisitError"] = "Тази промяна на статуса вече не е налична.";
            return RedirectToAction(nameof(Index), new { id = visit.Order.Id });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var changed = await visibleVisits
            .Where(item => item.Id == id && item.Status == visit.Status && item.WorkOrder!.Status == visit.Order.Status)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, next), cancellationToken);
        if (changed == 1 && next == VisitStatus.Confirmed)
        {
            var masterUserId = await visibleVisits.Where(item => item.Id == id)
                .Select(item => item.WorkOrder!.ServiceOffer!.MasterProfile!.UserId)
                .SingleAsync(cancellationToken);

            db.Notifications.Add(new UserNotification
            {
                RecipientUserId = masterUserId,
                Kind = NotificationKind.VisitConfirmed,
                TargetId = visit.Order.Id,
                Subject = visit.Order.Title
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        TempData[changed == 1 ? "VisitSuccess" : "VisitError"] = changed == 1
            ? "Статусът на посещението е обновен."
            : "Посещението вече е променено. Виж текущия му статус.";
        return RedirectToAction(nameof(Index), new { id = visit.Order.Id });
    }

    private IQueryable<Visit> VisitsForParticipant(string userId)
    {
        var orderIds = db.WorkOrders.ForParticipant(userId).Select(order => order.Id);
        return db.Visits.AsNoTracking().Where(visit => orderIds.Contains(visit.WorkOrderId));
    }

    private Task<VisitOrder?> FindOrderAsync(int id, string userId, CancellationToken cancellationToken) =>
        db.WorkOrders.AsNoTracking().ForParticipant(userId)
            .Where(order => order.Id == id)
            .Select(order => new VisitOrder(
                order.Id, order.ServiceRequest!.Title, order.Status, order.ServiceOffer!.MasterProfile!.UserId == userId))
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<IActionResult> ShowVisitsAsync(
        int? id, string userId, ScheduleVisitInput appointment, CancellationToken cancellationToken)
    {
        var visits = VisitsForParticipant(userId);
        VisitOrder? order = null;
        if (id is int orderId)
        {
            order = await FindOrderAsync(orderId, userId, cancellationToken);
            if (order is null)
            {
                return NotFound();
            }

            visits = visits.Where(visit => visit.WorkOrderId == orderId);
        }

        var nowUtc = DateTime.UtcNow;
        var entries = await ToSummaries(visits
            .OrderBy(visit => visit.StartsAtUtc < nowUtc)
            .ThenBy(visit => visit.StartsAtUtc)
            .ThenBy(visit => visit.Id), userId)
            .ToListAsync(cancellationToken);
        return View(nameof(Index), new VisitPageViewModel(order, entries, appointment, nowUtc));
    }

    private static IQueryable<VisitSummary> ToSummaries(IQueryable<Visit> visits, string userId) =>
        visits.Select(visit => new VisitSummary(
            visit.Id,
            new VisitOrder(visit.WorkOrderId, visit.WorkOrder!.ServiceRequest!.Title, visit.WorkOrder.Status,
                visit.WorkOrder.ServiceOffer!.MasterProfile!.UserId == userId),
            visit.StartsAtUtc, visit.EndsAtUtc, visit.Status, visit.Notes));
}
