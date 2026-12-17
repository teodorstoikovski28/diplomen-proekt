using System.Security.Claims;
using MaystorHub.Web.Data;
using MaystorHub.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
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
    public async Task<IActionResult> Complete([FromRoute] int id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        var orderQuery = db.WorkOrders.ForParticipant(userId).Where(order => order.Id == id);
        var details = await orderQuery.Select(order => new
        {
            order.ServiceRequestId,
            order.ServiceRequest!.ClientUserId,
            order.ServiceRequest.Title,
            IsMaster = order.ServiceOffer!.MasterProfile!.UserId == userId
        }).SingleOrDefaultAsync(cancellationToken);
        if (details is null)
        {
            return NotFound();
        }

        if (!details.IsMaster)
        {
            return Forbid();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var completedAt = DateTime.UtcNow;
        var changed = await orderQuery
            .Where(order => order.ServiceOffer!.MasterProfile!.UserId == userId
                && (order.Status == WorkOrderStatus.Confirmed || order.Status == WorkOrderStatus.InProgress))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(order => order.Status, WorkOrderStatus.Completed)
                .SetProperty(order => order.CompletedAtUtc, completedAt), cancellationToken);
        if (changed == 0)
        {
            TempData["WorkOrderWarning"] = "Статусът на поръчката вече е променен.";
            return RedirectToAction(nameof(Details), new { id });
        }

        await db.ServiceRequests.Where(request => request.Id == details.ServiceRequestId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(request => request.Status, ServiceRequestStatus.Completed),
                cancellationToken);
        db.Notifications.Add(new UserNotification
        {
            RecipientUserId = details.ClientUserId,
            Kind = NotificationKind.WorkOrderCompleted,
            TargetId = id,
            Subject = details.Title
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        TempData["WorkOrderSuccess"] = "Поръчката е завършена. Клиентът може да остави оценка.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitReview(
        [FromRoute] int id,
        [Bind(Prefix = "ReviewInput")] CreateOrderReviewInput review,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        var order = await db.WorkOrders.ForParticipant(userId).Where(item => item.Id == id)
            .Select(item => new
            {
                item.Status,
                item.ServiceRequest!.ClientUserId,
                item.ServiceOffer!.MasterProfileId,
                HasReview = item.Review != null
            }).SingleOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return NotFound();
        }

        if (order.ClientUserId != userId)
        {
            return Forbid();
        }

        if (order.Status != WorkOrderStatus.Completed || order.HasReview)
        {
            TempData["WorkOrderWarning"] = order.HasReview
                ? "Вече има оценка за тази поръчка."
                : "Оценка може да се остави след завършване на поръчката.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (!ModelState.IsValid || review.Rating is not int rating)
        {
            return await ShowDetailsAsync(id, userId, new SendOrderMessageInput(), cancellationToken, review);
        }

        db.Reviews.Add(new Review
        {
            WorkOrderId = id,
            MasterProfileId = order.MasterProfileId,
            ClientUserId = userId,
            Rating = rating,
            Comment = review.Comment?.Trim()
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            TempData["WorkOrderSuccess"] = "Оценката ти е публикувана.";
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            TempData["WorkOrderWarning"] = "Вече има оценка за тази поръчка.";
        }

        return RedirectToAction(nameof(Details), controllerName: null, routeValues: new { id }, fragment: "review");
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
        int id, string userId, SendOrderMessageInput message, CancellationToken cancellationToken,
        CreateOrderReviewInput? reviewInput = null)
    {
        var orderQuery = db.WorkOrders.AsNoTracking().ForParticipant(userId).Where(order => order.Id == id);
        var order = await orderQuery.ToSummaries().SingleOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return NotFound();
        }

        var completion = await orderQuery.Select(item => new
        {
            item.CompletedAtUtc,
            IsMaster = item.ServiceOffer!.MasterProfile!.UserId == userId,
            Review = item.Review == null ? null : new OrderReview(item.Review.Rating, item.Review.Comment)
        }).SingleOrDefaultAsync(cancellationToken);
        if (completion is null)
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

        return View(nameof(Details), new WorkOrderDetailsViewModel(order, messages, message,
            completion.IsMaster, completion.CompletedAtUtc, completion.Review, reviewInput ?? new CreateOrderReviewInput()));
    }
}
