using System.Data;
using MaystorHub.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MaystorHub.Web.Data;

public static class DevelopmentMasterSeeder
{
    private const string DemoUserId = "maystorhub-development-master";
    private const string DemoEmail = "master.demo@maystorhub.test";
    private const string CatalogUserPrefix = "maystorhub-catalog-";

    private static readonly CatalogMaster[] Catalog =
    [
        new("plumbing-sofia", "Ивайло Стоянов", "София", 12,
            "Откривам течове и сменям смесители, сифони и спирателни кранове. Поемам и дребни поправки при монтаж на кухни.",
            [1, 5, 15]),
        new("plumbing-plovdiv", "Десислав Маринов", "Пловдив", 16,
            "Ремонтирам ВиК инсталации в апартаменти, монтирам санитария и възстановявам засегната облицовка след ремонт.",
            [1, 5, 7]),
        new("plumbing-varna", "Виктор Антонов", "Варна", 9,
            "Подменям водопроводни връзки и монтирам бойлери. Предлагам и сезонна профилактика на климатици.",
            [1, 6]),
        new("electrical-sofia", "Мартин Костадинов", "София", 11,
            "Диагностицирам проблеми с контакти, осветление и домашни уреди. Монтирам осветителни тела и климатична техника.",
            [2, 6, 13]),
        new("finishes-plovdiv", "Елена Неделчева", "Пловдив", 8,
            "Подготвям стени, шпакловам и боядисвам жилища. Полагам плочки и настилки при освежаване на кухни и коридори.",
            [3, 7, 10]),
        new("roof-burgas", "Никола Узунов", "Бургас", 18,
            "Откривам течове по покриви, ремонтирам улуци и подменям повредени керемиди. Работя и по външна изолация.",
            [8, 11]),
        new("furniture-ruse", "Борис Димитров", "Русе", 10,
            "Сглобявам корпусни мебели, монтирам кухни и полагам ламинат. Регулирам вратички и подменям мебелен обков.",
            [4, 10, 15]),
        new("furniture-sofia", "Яна Митева", "София", 6,
            "Сглобявам мебели и монтирам шкафове, рафтове и щори. Поемам довършителни работи след монтаж на кухня.",
            [4, 9, 15]),
        new("doors-stara-zagora", "Стефан Христов", "Стара Загора", 14,
            "Регулирам дограма и интериорни врати. Сменям брави, дръжки и патрони и отстранявам дребни повреди по обкова.",
            [5, 9, 12]),
        new("garden-tarnovo", "Радослав Киров", "Велико Търново", 7,
            "Поддържам дворове и градини, кося тревни площи и подрязвам жив плет. Почиствам улуци на едноетажни къщи.",
            [8, 14])
    ];

    public static async Task SeedAsync(IServiceProvider services, string password)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var user = await users.FindByIdAsync(DemoUserId);
        if (user is null)
        {
            user = new IdentityUser { Id = DemoUserId, UserName = DemoEmail, Email = DemoEmail };
            EnsureSuccess(await users.CreateAsync(user, password));
        }

        if (!await users.IsInRoleAsync(user, "Master"))
        {
            EnsureSuccess(await users.AddToRoleAsync(user, "Master"));
        }

        var activeCategoryIds = await db.ServiceCategories
            .Where(category => category.IsActive)
            .Select(category => category.Id)
            .ToHashSetAsync();
        var demoProfile = await db.MasterProfiles
            .Include(profile => profile.Services)
            .SingleOrDefaultAsync(profile => profile.UserId == DemoUserId);
        if (demoProfile is null)
        {
            demoProfile = new MasterProfile
            {
                UserId = DemoUserId,
                DisplayName = "Демо майстор",
                City = "София",
                Status = MasterProfileStatus.Approved
            };
            db.MasterProfiles.Add(demoProfile);
        }

        demoProfile.IsDemo = true;
        var demoServices = demoProfile.Services.Select(service => service.ServiceCategoryId).ToHashSet();
        foreach (var categoryId in activeCategoryIds.Except(demoServices))
        {
            demoProfile.Services.Add(new MasterService { ServiceCategoryId = categoryId });
        }

        var catalogUserIds = Catalog.Select(master => CatalogUserPrefix + master.Slug).ToArray();
        var existingCatalog = await db.MasterProfiles
            .Where(profile => catalogUserIds.Contains(profile.UserId))
            .Select(profile => profile.UserId)
            .ToHashSetAsync();

        foreach (var sample in Catalog)
        {
            var userId = CatalogUserPrefix + sample.Slug;
            if (existingCatalog.Contains(userId))
            {
                continue;
            }

            if (await users.FindByIdAsync(userId) is null)
            {
                var email = sample.Slug + "@catalog.maystorhub.test";
                EnsureSuccess(await users.CreateAsync(new IdentityUser { Id = userId, UserName = email, Email = email }));
            }

            db.MasterProfiles.Add(new MasterProfile
            {
                UserId = userId,
                DisplayName = sample.Name,
                City = sample.City,
                YearsExperience = sample.YearsExperience,
                Bio = sample.Bio,
                Status = MasterProfileStatus.Approved,
                IsDemo = true,
                Services = sample.CategoryIds.Where(activeCategoryIds.Contains)
                    .Select(categoryId => new MasterService { ServiceCategoryId = categoryId })
                    .ToList()
            });
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static void EnsureSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(error => error.Description));
            throw new InvalidOperationException($"Неуспешна настройка на демо каталога: {errors}");
        }
    }

    private sealed record CatalogMaster(
        string Slug, string Name, string City, int YearsExperience, string Bio, int[] CategoryIds);
}
