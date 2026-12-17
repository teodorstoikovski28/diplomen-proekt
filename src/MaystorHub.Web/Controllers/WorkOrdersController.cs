using System.Security.Claims;
using MaystorHub.Web.Data;
using MaystorHub.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MaystorHub.Web.Controllers;

[Authorize]
public sealed class WorkOrdersController(ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        var orders = await db.WorkOrders.AsNoTracking()
            .ForParticipant(userId)
            .OrderByDescending(order => order.CreatedAtUtc)
            .ThenByDescending(order => order.Id)
            .ToSummaries()
            .ToListAsync(cancellationToken);

        return View(orders);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        return await ShowDetailsAsync(id, userId, new SendOrderMessageInput(), cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendMessage(
        [FromRoute] int id,
        [Bind(Prefix = "Message")] SendOrderMessageInput message,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return await ShowDetailsAsync(id, userId, message, cancellationToken);
        }

        var recipient = await db.WorkOrders.ForParticipant(userId)
            .Where(order => order.Id == id)
            .Select(order => new
            {
                order.ServiceRequestId,
                order.ServiceRequest!.Title,
                UserId = order.ServiceRequest.ClientUserId == userId
                    ? order.ServiceOffer!.MasterProfile!.UserId
                    : order.ServiceRequest.ClientUserId
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (recipient is null)
        {
            return NotFound();
        }

        db.ConversationMessages.Add(new ConversationMessage
        {
            ServiceRequestId = recipient.ServiceRequestId,
            SenderUserId = userId,
            Body = message.Body.Trim()
        });
        db.Notifications.Add(new UserNotification
        {
            RecipientUserId = recipient.UserId,
            Kind = NotificationKind.OrderMessageReceived,
            TargetId = id,
            Subject = recipient.Title
        });
        await db.SaveChangesAsync(cancellationToken);

        return RedirectToAction(nameof(Details), controllerName: null, routeValues: new { id }, fragment: "messages");
    }

    private async Task<IActionResult> ShowDetailsAsync(
        int id, string userId, SendOrderMessageInput message, CancellationToken cancellationToken)
    {
        var orderQuery = db.WorkOrders.AsNoTracking().ForParticipant(userId).Where(order => order.Id == id);
        var order = await orderQuery.ToSummaries().SingleOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return NotFound();
        }

        var messages = await orderQuery
            .SelectMany(order => order.ServiceRequest!.Messages.Where(item =>
                item.SenderUserId == order.ServiceRequest.ClientUserId
                || item.SenderUserId == order.ServiceOffer!.MasterProfile!.UserId))
            .OrderBy(item => item.SentAtUtc)
            .ThenBy(item => item.Id)
            .Select(item => new OrderMessage(item.Body, item.SentAtUtc, item.SenderUserId == userId))
            .ToListAsync(cancellationToken);

        return View(nameof(Details), new WorkOrderDetailsViewModel(order, messages, message));
    }
}
