using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentJournal.Models;

namespace StudentJournal.Data;

/// <summary>Применяет миграции и создаёт роли и первого администратора при запуске.</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var config = sp.GetRequiredService<IConfiguration>();
        var logger = sp.GetRequiredService<ILogger<AppDbContext>>();

        await db.Database.MigrateAsync();

        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        var email = config["SeedAdmin:Email"];
        var password = config["SeedAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return;

        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        if (await userManager.FindByEmailAsync(email) is not null)
            return;

        var admin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            LastName = config["SeedAdmin:LastName"] ?? "Администратор",
            FirstName = config["SeedAdmin:FirstName"] ?? "Системный"
        };

        var result = await userManager.CreateAsync(admin, password);
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(admin, Roles.Admin);
            logger.LogInformation("Создан администратор {Email}", email);
        }
        else
        {
            logger.LogError("Не удалось создать администратора: {Errors}",
                string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }
}
