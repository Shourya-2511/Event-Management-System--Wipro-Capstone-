using EventManagement.Domain.Constants;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Persistence;

/// <summary>
/// Runs at startup: applies EF Core migrations, creates the three roles, seeds the
/// SuperAdmin from configuration (SeedAdmin__Email / SeedAdmin__Password env vars) and,
/// optionally, demo data for local development.
/// </summary>
public static class DbInitializer
{
    public static async Task InitialiseAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");
        var config = sp.GetRequiredService<IConfiguration>();
        var db = sp.GetRequiredService<AppDbContext>();

        try
        {
            await ApplySchemaAsync(db, logger, ct);
            await SeedRolesAsync(sp.GetRequiredService<RoleManager<IdentityRole>>(), logger);

            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
            await SeedSuperAdminAsync(userManager, config, logger);

            if (config.GetValue<bool>("SeedDemoData"))
            {
                await SeedDemoDataAsync(db, userManager, config, logger, ct);
            }
        }
        catch (Exception ex)
        {
            // Do not crash the host: /health will report the database as unhealthy instead,
            // which is far easier to diagnose on App Service than a startup failure.
            logger.LogError(ex, "Database initialisation failed");
        }
    }

    private static async Task ApplySchemaAsync(AppDbContext db, ILogger logger, CancellationToken ct)
    {
        if (db.Database.IsSqlite())
        {
            // Migrations are generated for SQL Server; SQLite (local dev) builds the schema from the model.
            await db.Database.EnsureCreatedAsync(ct);
            logger.LogInformation("SQLite database ensured");
            return;
        }

        if (db.Database.GetMigrations().Any())
        {
            await db.Database.MigrateAsync(ct);
            logger.LogInformation("EF Core migrations applied");
        }
        else
        {
            logger.LogWarning(
                "No EF Core migrations found - creating schema with EnsureCreated. " +
                "Run 'dotnet ef migrations add InitialCreate' before deploying to production.");
            await db.Database.EnsureCreatedAsync(ct);
        }
    }

    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager, ILogger logger)
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
                logger.LogInformation("Created role {Role}", role);
            }
        }
    }

    private static async Task SeedSuperAdminAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration config,
        ILogger logger)
    {
        var email = config["SeedAdmin:Email"];
        var password = config["SeedAdmin:Password"];
        var fullName = config["SeedAdmin:FullName"] ?? "System Administrator";

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("SeedAdmin:Email / SeedAdmin:Password not configured - SuperAdmin not seeded.");
            return;
        }

        var admin = await userManager.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName
            };

            var result = await userManager.CreateAsync(admin, password);
            if (!result.Succeeded)
            {
                logger.LogError(
                    "Could not create SuperAdmin: {Errors}",
                    string.Join("; ", result.Errors.Select(e => e.Description)));
                return;
            }

            logger.LogInformation("SuperAdmin account {Email} created", email);
        }

        if (!await userManager.IsInRoleAsync(admin, Roles.SuperAdmin))
        {
            await userManager.AddToRoleAsync(admin, Roles.SuperAdmin);
        }
    }

    private static async Task SeedDemoDataAsync(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        IConfiguration config,
        ILogger logger,
        CancellationToken ct)
    {
        if (await db.Events.AnyAsync(ct))
        {
            return;
        }

        var password = config["DemoUsers:Password"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("SeedDemoData is true but DemoUsers:Password is empty - skipping demo data.");
            return;
        }

        var organiser = await EnsureUserAsync(userManager, "organiser@xyzevents.local", "Olivia Organiser", Roles.EventOrganiser, password);
        await EnsureUserAsync(userManager, "participant@xyzevents.local", "Paul Participant", Roles.Participant, password);
        await EnsureUserAsync(userManager, "participant2@xyzevents.local", "Priya Participant", Roles.Participant, password);

        if (organiser is null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var samples = new[]
        {
            (".NET 8 Architecture Conference", "Clean Architecture, minimal APIs and cloud-native .NET.", EventCategory.Conference, 14, "Bengaluru Convention Centre", 200),
            ("Azure Fundamentals Training", "Hands-on Azure App Service, Azure SQL and GitHub Actions.", EventCategory.Training, 7, "Online - Microsoft Teams", 50),
            ("React + Tailwind Workshop", "Build a production-ready SPA in one day.", EventCategory.Workshop, 10, "Pune Innovation Hub", 2),
            ("Hack the Future 2027", "24-hour hackathon on AI for social good.", EventCategory.Hackathon, 30, "Hyderabad Tech Park", 120),
            ("Diwali Cultural Evening", "Music, dance and food with the XYZ family.", EventCategory.Cultural, 21, "XYZ Campus Auditorium", 300)
        };

        foreach (var (title, description, category, daysAhead, location, capacity) in samples)
        {
            var start = now.Date.AddDays(daysAhead).AddHours(10);
            var ev = Event.Create(title, description, category, start, start.AddHours(6), location, capacity, organiser.Id, now);
            ev.Publish(now);
            db.Events.Add(ev);
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Demo data seeded ({Count} events)", samples.Length);
    }

    private static async Task<ApplicationUser?> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string fullName,
        string role,
        string password)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is not null)
        {
            return user;
        }

        user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = fullName };
        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            return null;
        }

        await userManager.AddToRoleAsync(user, role);
        return user;
    }
}
