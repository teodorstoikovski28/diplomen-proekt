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

        var orders = await db.WorkOrders
            .Where(order => order.ServiceRequest!.ClientUserId == userId
                || order.ServiceOffer!.MasterProfile!.UserId == userId)
            .OrderByDescending(order => order.CreatedAtUtc)
            .ThenByDescending(order => order.Id)
            .Select(order => new WorkOrderSummary(
                order.Id,
                order.ServiceRequest!.Title,
                order.ServiceRequest.City,
                order.ServiceOffer!.MasterProfile!.DisplayName,
                order.AgreedPrice,
                order.ServiceOffer.EstimatedDays,
                order.Status))
            .ToListAsync(cancellationToken);

        return View(orders);
    }
}
