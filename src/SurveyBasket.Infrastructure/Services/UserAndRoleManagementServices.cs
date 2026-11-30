using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SurveyBasket.Application.Abstractions.Services;
using SurveyBasket.Application.Features.Roles.Contracts;
using SurveyBasket.Application.Features.Users.Contracts;
using SurveyBasket.Domain.Abstractions;
using SurveyBasket.Domain.Constants;
using SurveyBasket.Domain.Errors;
using SurveyBasket.Infrastructure.Identity;
using SurveyBasket.Infrastructure.Persistence;

namespace SurveyBasket.Infrastructure.Services;

internal sealed class UserManagementService(
    UserManager<ApplicationUser> userManager,
    IRoleManagementService roleService,
    ApplicationDbContext dbContext) : IUserManagementService
{
    public async Task<IReadOnlyList<UserResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var usersWithRoles = await (
            from u in dbContext.Users.AsNoTracking()
            join ur in dbContext.UserRoles.AsNoTracking() on u.Id equals ur.UserId into userRolesGroup
            from ur in userRolesGroup.DefaultIfEmpty()
            join r in dbContext.Roles.AsNoTracking() on ur.RoleId equals r.Id into rolesGroup
            from r in rolesGroup.DefaultIfEmpty()
            select new
            {
                u.Id,
                u.FirstName,
                u.LastName,
                u.Email,
                u.IsDisabled,
                RoleName = r != null ? r.Name : null
            })
            .ToListAsync(cancellationToken);

        return usersWithRoles
            .GroupBy(u => new { u.Id, u.FirstName, u.LastName, u.Email, u.IsDisabled })
            .Select(g => new UserResponse(
                g.Key.Id,
                g.Key.FirstName,
                g.Key.LastName,
                g.Key.Email ?? string.Empty,
                g.Key.IsDisabled,
                g.Where(x => x.RoleName is not null).Select(x => x.RoleName!).Distinct().ToList()))
            .ToList();
    }

    public async Task<Result<UserResponse>> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return Result.Failure<UserResponse>(UserErrors.NotFound);
        }

        var roles = await userManager.GetRolesAsync(user);
        return Result.Success(new UserResponse(
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email ?? string.Empty,
            user.IsDisabled,
            roles.ToList()));
    }

    public async Task<Result<UserResponse>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        if (await userManager.Users.AnyAsync(u => u.Email == request.Email, cancellationToken))
        {
            return Result.Failure<UserResponse>(UserErrors.DuplicatedEmail);
        }

        var allowedRoles = (await roleService.GetAllAsync(includeDisabled: false, cancellationToken))
            .Select(r => r.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (request.Roles.Any(r => !allowedRoles.Contains(r)))
        {
            return Result.Failure<UserResponse>(UserErrors.InvalidRoles);
        }

        var user = new ApplicationUser
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = request.Email.Trim(),
            UserName = request.Email.Trim(),
            EmailConfirmed = true
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            var err = result.Errors.First();
            return Result.Failure<UserResponse>(Error.Validation(err.Code, err.Description));
        }

        await userManager.AddToRolesAsync(user, request.Roles);

        return Result.Success(new UserResponse(
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email,
            user.IsDisabled,
            request.Roles));
    }

    public async Task<Result> UpdateAsync(string id, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        if (await userManager.Users.AnyAsync(u => u.Email == request.Email && u.Id != id, cancellationToken))
        {
            return Result.Failure(UserErrors.DuplicatedEmail);
        }

        var allowedRoles = (await roleService.GetAllAsync(includeDisabled: false, cancellationToken))
            .Select(r => r.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (request.Roles.Any(r => !allowedRoles.Contains(r)))
        {
            return Result.Failure(UserErrors.InvalidRoles);
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound);
        }

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        user.Email = request.Email.Trim();
        user.UserName = request.Email.Trim();

        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            var err = updateResult.Errors.First();
            return Result.Failure(Error.Validation(err.Code, err.Description));
        }

        await dbContext.UserRoles.Where(ur => ur.UserId == id).ExecuteDeleteAsync(cancellationToken);
        await userManager.AddToRolesAsync(user, request.Roles);

        return Result.Success();
    }

    public async Task<Result> ToggleStatusAsync(string id, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound);
        }

        user.IsDisabled = !user.IsDisabled;
        await userManager.UpdateAsync(user);
        return Result.Success();
    }

    public async Task<Result> UnlockAsync(string id, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound);
        }

        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        return Result.Success();
    }
}

internal sealed class RoleManagementService(
    RoleManager<ApplicationRole> roleManager,
    ApplicationDbContext dbContext) : IRoleManagementService
{
    public async Task<IReadOnlyList<RoleResponse>> GetAllAsync(bool includeDisabled = false, CancellationToken cancellationToken = default) =>
        await roleManager.Roles
            .AsNoTracking()
            .Where(r => !r.IsDefault && (!r.IsDeleted || includeDisabled))
            .Select(r => new RoleResponse(r.Id, r.Name ?? string.Empty, r.IsDeleted))
            .ToListAsync(cancellationToken);

    public async Task<Result<RoleDetailResponse>> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return Result.Failure<RoleDetailResponse>(RoleErrors.NotFound);
        }

        var permissions = await roleManager.GetClaimsAsync(role);
        return Result.Success(new RoleDetailResponse(
            role.Id,
            role.Name ?? string.Empty,
            role.IsDeleted,
            permissions.Where(c => c.Type == Permissions.Type).Select(c => c.Value).ToList()));
    }

    public async Task<Result<RoleDetailResponse>> CreateAsync(RoleRequest request, CancellationToken cancellationToken = default)
    {
        if (await roleManager.RoleExistsAsync(request.Name))
        {
            return Result.Failure<RoleDetailResponse>(RoleErrors.DuplicatedRole);
        }

        var allowedPermissions = Permissions.GetAllPermissions().ToHashSet();
        if (request.Permissions.Any(p => !allowedPermissions.Contains(p)))
        {
            return Result.Failure<RoleDetailResponse>(RoleErrors.InvalidPermissions);
        }

        var role = new ApplicationRole
        {
            Name = request.Name.Trim(),
            ConcurrencyStamp = Guid.CreateVersion7().ToString()
        };

        var result = await roleManager.CreateAsync(role);
        if (!result.Succeeded)
        {
            var err = result.Errors.First();
            return Result.Failure<RoleDetailResponse>(Error.Validation(err.Code, err.Description));
        }

        var claims = request.Permissions
            .Distinct()
            .Select(p => new IdentityRoleClaim<string>
            {
                ClaimType = Permissions.Type,
                ClaimValue = p,
                RoleId = role.Id
            });

        await dbContext.RoleClaims.AddRangeAsync(claims, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new RoleDetailResponse(role.Id, role.Name, role.IsDeleted, request.Permissions));
    }

    public async Task<Result> UpdateAsync(string id, RoleRequest request, CancellationToken cancellationToken = default)
    {
        if (await roleManager.Roles.AnyAsync(r => r.Name == request.Name && r.Id != id, cancellationToken))
        {
            return Result.Failure(RoleErrors.DuplicatedRole);
        }

        var allowedPermissions = Permissions.GetAllPermissions().ToHashSet();
        if (request.Permissions.Any(p => !allowedPermissions.Contains(p)))
        {
            return Result.Failure(RoleErrors.InvalidPermissions);
        }

        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return Result.Failure(RoleErrors.NotFound);
        }

        role.Name = request.Name.Trim();
        var updateResult = await roleManager.UpdateAsync(role);
        if (!updateResult.Succeeded)
        {
            var err = updateResult.Errors.First();
            return Result.Failure(Error.Validation(err.Code, err.Description));
        }

        var currentPermissions = await dbContext.RoleClaims
            .Where(rc => rc.RoleId == id && rc.ClaimType == Permissions.Type && rc.ClaimValue != null)
            .Select(rc => rc.ClaimValue!)
            .ToListAsync(cancellationToken);

        var newPermissions = request.Permissions
            .Except(currentPermissions)
            .Select(p => new IdentityRoleClaim<string>
            {
                ClaimType = Permissions.Type,
                ClaimValue = p,
                RoleId = id
            });

        var removedPermissions = currentPermissions.Except(request.Permissions).ToList();

        if (removedPermissions.Count > 0)
        {
            await dbContext.RoleClaims
                .Where(rc => rc.RoleId == id && rc.ClaimType == Permissions.Type && removedPermissions.Contains(rc.ClaimValue!))
                .ExecuteDeleteAsync(cancellationToken);
        }

        await dbContext.RoleClaims.AddRangeAsync(newPermissions, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> ToggleStatusAsync(string id, CancellationToken cancellationToken = default)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return Result.Failure(RoleErrors.NotFound);
        }

        role.IsDeleted = !role.IsDeleted;
        await roleManager.UpdateAsync(role);
        return Result.Success();
    }
}
