using MaystorHub.Web.Data;
using MaystorHub.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace MaystorHub.Web.Controllers;

public class MastersController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(
        string? search, string? city, int? categoryId, CancellationToken cancellationToken)
    {
        var profiles = db.MasterProfiles
            .AsNoTracking()
            .Where(profile => profile.Status == MasterProfileStatus.Approved);

        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        city = string.IsNullOrWhiteSpace(city) ? null : city.Trim();
        if (search is not null)
        {
            profiles = profiles.Where(profile => profile.DisplayName.Contains(search)
                || (profile.Bio != null && profile.Bio.Contains(search)));
        }

        if (city is not null)
        {
            profiles = profiles.Where(profile => profile.City.Contains(city));
        }

        if (categoryId is int selectedCategory)
        {
            profiles = profiles.Where(profile => profile.Services.Any(service =>
                service.ServiceCategoryId == selectedCategory && service.ServiceCategory!.IsActive));
        }

        var masters = await profiles
            .Include(profile => profile.Services.Where(service => service.ServiceCategory!.IsActive))
                .ThenInclude(service => service.ServiceCategory)
            .OrderBy(profile => profile.DisplayName)
            .ThenBy(profile => profile.Id)
            .ToListAsync(cancellationToken);

        var categories = await db.ServiceCategories
            .Where(category => category.IsActive)
            .OrderBy(category => category.Name)
            .Select(category => new SelectListItem(category.Name, category.Id.ToString()))
            .ToListAsync(cancellationToken);

        return View(new MastersIndexViewModel(search, city, categoryId, categories, masters));
    }
}
