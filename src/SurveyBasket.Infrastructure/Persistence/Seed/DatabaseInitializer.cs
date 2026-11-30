using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SurveyBasket.Domain.Constants;
using SurveyBasket.Infrastructure.Identity;

namespace SurveyBasket.Infrastructure.Persistence.Seed;

public sealed class DatabaseInitializer(
    ApplicationDbContext dbContext,
    RoleManager<ApplicationRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IConfiguration configuration,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.MigrateAsync(cancellationToken);
        await SeedRolesAndPermissionsAsync(cancellationToken);
        await SeedAdminUserAsync();
    }

    private async Task SeedRolesAndPermissionsAsync(CancellationToken cancellationToken)
    {
        var adminRole = await roleManager.FindByNameAsync(DefaultRoles.Admin);
        if (adminRole is null)
        {
            adminRole = new ApplicationRole
            {
                Id = DefaultRoles.AdminRoleId,
                Name = DefaultRoles.Admin,
                NormalizedName = DefaultRoles.Admin.ToUpperInvariant(),
                ConcurrencyStamp = DefaultRoles.AdminRoleConcurrencyStamp,
                IsDefault = false
            };

            await roleManager.CreateAsync(adminRole);
            logger.LogInformation("Created default role {RoleName}", DefaultRoles.Admin);
        }

        var existingClaims = await dbContext.RoleClaims
            .Where(rc => rc.RoleId == adminRole.Id && rc.ClaimType == Permissions.Type)
            .Select(rc => rc.ClaimValue!)
            .ToListAsync(cancellationToken);

        var missingPermissions = Permissions.GetAllPermissions()
            .Except(existingClaims, StringComparer.Ordinal)
            .ToList();

        foreach (var permission in missingPermissions)
        {
            await roleManager.AddClaimAsync(adminRole, new Claim(Permissions.Type, permission));
        }

        var memberRole = await roleManager.FindByNameAsync(DefaultRoles.Member);
        if (memberRole is null)
        {
            memberRole = new ApplicationRole
            {
                Id = DefaultRoles.MemberRoleId,
                Name = DefaultRoles.Member,
                NormalizedName = DefaultRoles.Member.ToUpperInvariant(),
                ConcurrencyStamp = DefaultRoles.MemberRoleConcurrencyStamp,
                IsDefault = true
            };

            await roleManager.CreateAsync(memberRole);
            logger.LogInformation("Created default role {RoleName}", DefaultRoles.Member);
        }
    }

    private async Task SeedAdminUserAsync()
    {
        var adminEmail = configuration["AdminSeed:Email"];
        var adminPassword = configuration["AdminSeed:Password"];

        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            return;
        }

        var adminUser = await userManager.FindByEmailAsync(adminEmail);
        if (adminUser is null)
        {
            adminUser = new ApplicationUser
            {
                Id = DefaultUsers.SystemUserId,
                FirstName = DefaultUsers.AdminFirstName,
                LastName = DefaultUsers.AdminLastName,
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true
            };

            var createResult = await userManager.CreateAsync(adminUser, adminPassword);
            if (createResult.Succeeded)
            {
                await userManager.AddToRoleAsync(adminUser, DefaultRoles.Admin);
                logger.LogInformation("Seeded administrator account {Email}", adminEmail);
            }
        }
        else if (!await userManager.IsInRoleAsync(adminUser, DefaultRoles.Admin))
        {
            await userManager.AddToRoleAsync(adminUser, DefaultRoles.Admin);
        }
    }
}
