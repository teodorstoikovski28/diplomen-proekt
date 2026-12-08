using System.Security.Claims;
using MaystorHub.Web.Data;
using MaystorHub.Web.Models;
using MaystorHub.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace MaystorHub.Web.Controllers;

public class RequestsController(ApplicationDbContext db, OfferService offers) : Controller
{
    public async Task<IActionResult> Index()
    {
        var requests = await db.ServiceRequests
            .AsNoTracking()
            .Where(request => request.Status == ServiceRequestStatus.Open)
            .Include(request => request.ServiceCategory)
            .OrderByDescending(request => request.CreatedAtUtc)
            .ToListAsync();

        return View(requests);
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var clientUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (clientUserId is null)
        {
            return Forbid();
        }

        var request = await db.ServiceRequests
            .AsNoTracking()
            .Include(request => request.ServiceCategory)
            .Include(request => request.Offers.OrderBy(offer => offer.CreatedAtUtc))
                .ThenInclude(offer => offer.MasterProfile)
            .SingleOrDefaultAsync(request => request.Id == id && request.ClientUserId == clientUserId, cancellationToken);

        return request is null ? NotFound() : View(request);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptOffer([FromRoute] int id, int offerId, CancellationToken cancellationToken)
    {
        var clientUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (clientUserId is null)
        {
            return Forbid();
        }

        var result = await offers.AcceptAsync(id, offerId, clientUserId, cancellationToken);
        if (result == OfferAcceptanceResult.NotFound)
        {
            return NotFound();
        }

        if (result == OfferAcceptanceResult.Unavailable)
        {
            TempData["OfferUnavailable"] = "Тази оферта вече не може да бъде приета.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["WorkOrderCreated"] = "Офертата е приета и поръчката е създадена.";
        return RedirectToAction(nameof(WorkOrdersController.Index), "WorkOrders");
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Mine(CancellationToken cancellationToken)
    {
        var clientUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (clientUserId is null)
        {
            return Forbid();
        }

        var requests = await db.ServiceRequests
            .AsNoTracking()
            .Where(request => request.ClientUserId == clientUserId)
            .Include(request => request.ServiceCategory)
            .OrderByDescending(request => request.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return View(requests);
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Create(int? categoryId, CancellationToken cancellationToken)
    {
        var input = new CreateServiceRequestInput { ServiceCategoryId = categoryId };
        await LoadCategoriesAsync(input, cancellationToken);
        return View(input);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateServiceRequestInput input, CancellationToken cancellationToken)
    {
        var clientUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (clientUserId is null)
        {
            return Forbid();
        }

        if (input.ServiceCategoryId is int categoryId && !await db.ServiceCategories
            .AnyAsync(category => category.Id == categoryId && category.IsActive, cancellationToken))
        {
            ModelState.AddModelError(nameof(input.ServiceCategoryId), "Избери активна категория.");
        }

        if (!ModelState.IsValid || input.ServiceCategoryId is not int selectedCategoryId)
        {
            await LoadCategoriesAsync(input, cancellationToken);
            return View(input);
        }

        var request = new ServiceRequest
        {
            ClientUserId = clientUserId,
            ServiceCategoryId = selectedCategoryId,
            Title = input.Title.Trim(),
            Description = input.Description.Trim(),
            City = input.City.Trim()
        };

        db.ServiceRequests.Add(request);
        await db.SaveChangesAsync(cancellationToken);

        TempData["RequestCreated"] = "Заявката е публикувана.";
        return RedirectToAction(nameof(Mine));
    }

    private async Task LoadCategoriesAsync(CreateServiceRequestInput input, CancellationToken cancellationToken)
    {
        var categories = await db.ServiceCategories
            .AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.Name)
            .Select(category => new { category.Id, category.Name })
            .ToListAsync(cancellationToken);

        input.Categories = categories
            .Select(category => new SelectListItem(category.Name, category.Id.ToString()))
            .ToList();
    }
}
