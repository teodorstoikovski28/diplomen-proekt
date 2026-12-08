using System.Security.Claims;
using MaystorHub.Web.Models;
using MaystorHub.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MaystorHub.Web.Controllers;

[Authorize(Roles = "Master")]
public class OffersController(OfferService offers) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var masterId = userId is null ? null : await offers.FindApprovedMasterIdAsync(userId, cancellationToken);
        if (masterId is not int profileId || userId is null)
        {
            return Forbid();
        }

        return View(await offers.ListAsync(profileId, userId, cancellationToken));
    }

    [HttpGet]
    public async Task<IActionResult> Create([FromRoute] int id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var masterId = userId is null ? null : await offers.FindApprovedMasterIdAsync(userId, cancellationToken);
        if (masterId is not int profileId || userId is null)
        {
            return Forbid();
        }

        var request = await offers.FindAsync(id, profileId, userId, cancellationToken);
        if (request is null)
        {
            return NotFound();
        }

        if (request.HasOffer)
        {
            TempData["OfferNotice"] = "Вече си изпратил оферта по тази заявка.";
            return RedirectToAction(nameof(Index));
        }

        return View(new CreateOfferPage(request, new CreateOfferInput()));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromRoute] int id, [Bind(Prefix = "Input")] CreateOfferInput input,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        if (!ModelState.IsValid || input.ProposedPrice is not decimal price || input.EstimatedDays is not int days)
        {
            var masterId = await offers.FindApprovedMasterIdAsync(userId, cancellationToken);
            if (masterId is not int profileId)
            {
                return Forbid();
            }

            var request = await offers.FindAsync(id, profileId, userId, cancellationToken);
            return request is null ? NotFound() : View(new CreateOfferPage(request, input));
        }

        var result = await offers.SubmitAsync(id, userId, price, days, input.Message, cancellationToken);
        if (result == OfferSubmissionResult.NotApproved)
        {
            return Forbid();
        }

        if (result == OfferSubmissionResult.RequestUnavailable)
        {
            return NotFound();
        }

        TempData["OfferNotice"] = result == OfferSubmissionResult.Created
            ? "Офертата е изпратена до клиента."
            : "Вече си изпратил оферта по тази заявка.";
        return RedirectToAction(nameof(Index));
    }
}
