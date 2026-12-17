using System.Security.Claims;
using MaystorHub.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MaystorHub.Web.ViewComponents;

public sealed class NotificationNavViewComponent(ApplicationDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Content(string.Empty);
        }

        var unread = await db.Notifications.CountAsync(
            item => item.RecipientUserId == userId && item.ReadAtUtc == null, HttpContext.RequestAborted);
        return View(unread);
    }
}
