using System.Security.Claims;
using MaystorHub.Web.Data;
using MaystorHub.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MaystorHub.Web.Controllers;

[Authorize]
public sealed class NotificationsController(ApplicationDbContext db) : Controller
{
    private const int PageSize = 30;

    [HttpGet]
    public async Task<IActionResult> Index(long? before, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        var inbox = Inbox(userId);
        if (before is long cursor)
        {
            inbox = inbox.Where(item => item.Id < cursor);
        }

        var items = await inbox.AsNoTracking().OrderByDescending(item => item.Id)
            .Take(PageSize + 1).ToListAsync(cancellationToken);
        long? olderThan = null;
        if (items.Count > PageSize)
        {
            items.RemoveAt(PageSize);
            olderThan = items[^1].Id;
        }

        return View(new NotificationsPage(items, before, olderThan));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Open([FromRoute] long id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        var inbox = Inbox(userId).Where(item => item.Id == id);
        var notification = await inbox.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (notification is null)
        {
            return NotFound();
        }

        await MarkReadAsync(inbox, cancellationToken);

        var route = new { area = "", id = notification.TargetId };
        return notification.Kind switch
        {
            NotificationKind.OfferReceived => RedirectToAction(nameof(RequestsController.Details), "Requests", route),
            NotificationKind.OrderMessageReceived =>
                RedirectToAction(nameof(WorkOrdersController.Details), "WorkOrders", route, "messages"),
            NotificationKind.VisitConfirmed => RedirectToAction(nameof(VisitsController.Index), "Visits", route),
            NotificationKind.WorkOrderCompleted =>
                RedirectToAction(nameof(WorkOrdersController.Details), "WorkOrders", route, "review"),
            _ => RedirectToAction(nameof(Index))
        };
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        await MarkReadAsync(Inbox(userId), cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    private IQueryable<UserNotification> Inbox(string userId) =>
        db.Notifications.Where(item => item.RecipientUserId == userId);

    private static Task<int> MarkReadAsync(IQueryable<UserNotification> notifications, CancellationToken cancellationToken)
    {
        var readAt = DateTime.UtcNow;
        return notifications.Where(item => item.ReadAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.ReadAtUtc, readAt), cancellationToken);
    }
}
