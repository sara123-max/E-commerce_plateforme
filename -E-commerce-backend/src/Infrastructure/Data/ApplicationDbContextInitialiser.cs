using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Infrastructure.Data;

public static class InitialiserExtensions
{
    public static async Task InitialiseDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();

        var initialiser = scope.ServiceProvider.GetRequiredService<ApplicationDbContextInitialiser>();

        await initialiser.InitialiseAsync();
        await initialiser.SeedAsync();
    }
}

public class ApplicationDbContextInitialiser
{
    private readonly ILogger<ApplicationDbContextInitialiser> _logger;
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IConfiguration _configuration;

    public ApplicationDbContextInitialiser(
        ILogger<ApplicationDbContextInitialiser> logger,
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IConfiguration configuration)
    {
        _logger = logger;
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
        _configuration = configuration;
    }

    public async Task InitialiseAsync()
    {
        try
        {
            // Applies pending EF Core migrations. Existing data is never deleted.
            // (The template used EnsureDeleted + EnsureCreated, which wiped the database
            // on every start and bypassed migrations.)
            await _context.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while migrating the database.");
            throw;
        }
    }

    public async Task SeedAsync()
    {
        try
        {
            await TrySeedAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while seeding the database.");
            throw;
        }
    }

    public async Task TrySeedAsync()
    {
        // Subscription plans (decision D7). Only inserted when the table is empty:
        // prices changed later by the Super Admin are never overwritten.
        if (!await _context.Plans.AnyAsync())
        {
            _context.Plans.AddRange(
                Plan.Create("Starter", monthlyPrice: 110m, yearlyPrice: 1100m, maxProducts: 100, maxUsers: 2, sortOrder: 1),
                Plan.Create("Business", monthlyPrice: 300m, yearlyPrice: 3000m, maxProducts: 1000, maxUsers: 10, sortOrder: 2),
                Plan.Create("Enterprise", monthlyPrice: 400m, yearlyPrice: 4000m, maxProducts: null, maxUsers: null, sortOrder: 3));

            await _context.SaveChangesAsync();
        }

        // Platform role. Shop roles (Owner, Administrator...) are not Identity roles:
        // they are stored per shop in StoreMembers (decision D11).
        var superAdminRole = new IdentityRole(Roles.SuperAdmin);

        if (_roleManager.Roles.All(r => r.Name != superAdminRole.Name))
        {
            await _roleManager.CreateAsync(superAdminRole);
        }

        // Default development user. Credentials come from configuration (User Secrets),
        // never from source code. If they are not set, the user is simply not created.
        var adminEmail = _configuration["Seed:AdminEmail"];
        var adminPassword = _configuration["Seed:AdminPassword"];

        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            _logger.LogInformation("Seed:AdminEmail / Seed:AdminPassword not configured; skipping the default Super Admin.");
            return;
        }

        if (_userManager.Users.All(u => u.UserName != adminEmail))
        {
            var administrator = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "Super Admin",
                Kind = UserKind.PlatformAdmin,
            };
            var result = await _userManager.CreateAsync(administrator, adminPassword);

            if (!result.Succeeded)
            {
                _logger.LogWarning("Could not create the default Super Admin: {Errors}",
                    string.Join("; ", result.Errors.Select(e => e.Description)));
                return;
            }

            if (!string.IsNullOrWhiteSpace(superAdminRole.Name))
            {
                await _userManager.AddToRolesAsync(administrator, new[] { superAdminRole.Name });
            }
        }
    }
}
