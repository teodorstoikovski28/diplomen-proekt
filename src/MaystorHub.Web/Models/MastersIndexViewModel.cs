using Microsoft.AspNetCore.Mvc.Rendering;

namespace MaystorHub.Web.Models;

public sealed record MastersIndexViewModel(
    string? Search,
    string? City,
    int? CategoryId,
    IReadOnlyList<SelectListItem> Categories,
    IReadOnlyList<MasterProfile> Masters)
{
    public bool HasFilters => Search is not null || City is not null || CategoryId is not null;
}
