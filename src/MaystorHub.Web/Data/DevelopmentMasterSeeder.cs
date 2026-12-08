using MaystorHub.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MaystorHub.Web.Data;

public static class DevelopmentMasterSeeder
{
    private const string DemoUserId = "maystorhub-development-master";
    private const string DemoEmail = "master.demo@maystorhub.test";

    public static async Task SeedAsync(IServiceProvider services, string password)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        var user = await users.FindByIdAsync(DemoUserId);
        if (user is not null && await db.MasterProfiles.AnyAsync(profile => profile.UserId == user.Id))
        {
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        if (user is null)
        {
            user = new IdentityUser { Id = DemoUserId, UserName = DemoEmail, Email = DemoEmail };
            EnsureSuccess(await users.CreateAsync(user, password));
        }

        if (!await users.IsInRoleAsync(user, "Master"))
        {
            EnsureSuccess(await users.AddToRoleAsync(user, "Master"));
        }

        var categories = await db.ServiceCategories
            .Where(category => category.IsActive)
            .Select(category => category.Id)
            .ToListAsync();
        db.MasterProfiles.Add(new MasterProfile
        {
            UserId = user.Id,
            DisplayName = "Демо майстор",
            City = "София",
            Status = MasterProfileStatus.Approved,
            Services = categories.Select(categoryId => new MasterService { ServiceCategoryId = categoryId }).ToList()
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static void EnsureSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(error => error.Description));
            throw new InvalidOperationException($"Неуспешна настройка на пробния майстор: {errors}");
        }
    }
}
