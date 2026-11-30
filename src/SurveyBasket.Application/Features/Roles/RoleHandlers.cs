using FluentValidation;
using SurveyBasket.Application.Abstractions.Messaging;
using SurveyBasket.Application.Abstractions.Services;
using SurveyBasket.Application.Features.Roles.Contracts;
using SurveyBasket.Domain.Abstractions;
using SurveyBasket.Domain.Constants;

namespace SurveyBasket.Application.Features.Roles.Contracts
{
    public sealed record RoleResponse(
        string Id,
        string Name,
        bool IsDeleted);

    public sealed record RoleDetailResponse(
        string Id,
        string Name,
        bool IsDeleted,
        IReadOnlyList<string> Permissions);

    public sealed record RoleRequest(
        string Name,
        IReadOnlyList<string> Permissions);
}

namespace SurveyBasket.Application.Features.Roles
{
    public sealed record GetAllRolesQuery(bool IncludeDisabled = false) : IQuery<IReadOnlyList<RoleResponse>>;

    internal sealed class GetAllRolesQueryHandler(IRoleManagementService roleService)
        : IQueryHandler<GetAllRolesQuery, IReadOnlyList<RoleResponse>>
    {
        public async Task<Result<IReadOnlyList<RoleResponse>>> Handle(GetAllRolesQuery request, CancellationToken cancellationToken) =>
            Result.Success(await roleService.GetAllAsync(request.IncludeDisabled, cancellationToken));
    }

    public sealed record GetRoleByIdQuery(string Id) : IQuery<RoleDetailResponse>;

    internal sealed class GetRoleByIdQueryHandler(IRoleManagementService roleService)
        : IQueryHandler<GetRoleByIdQuery, RoleDetailResponse>
    {
        public Task<Result<RoleDetailResponse>> Handle(GetRoleByIdQuery request, CancellationToken cancellationToken) =>
            roleService.GetByIdAsync(request.Id, cancellationToken);
    }

    public sealed record CreateRoleCommand(string Name, IReadOnlyList<string> Permissions) : ICommand<RoleDetailResponse>;

    public sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
    {
        public CreateRoleCommandValidator()
        {
            var allowed = Permissions.GetAllPermissions().ToHashSet();

            RuleFor(x => x.Name).NotEmpty().Length(3, 200);
            RuleFor(x => x.Permissions)
                .NotEmpty()
                .Must(p => p is null || p.Distinct().Count() == p.Count)
                .WithMessage("Permissions cannot contain duplicates.")
                .Must(p => p is null || p.All(allowed.Contains))
                .WithMessage("One or more permissions are invalid.");
        }
    }

    internal sealed class CreateRoleCommandHandler(IRoleManagementService roleService)
        : ICommandHandler<CreateRoleCommand, RoleDetailResponse>
    {
        public Task<Result<RoleDetailResponse>> Handle(CreateRoleCommand request, CancellationToken cancellationToken) =>
            roleService.CreateAsync(new RoleRequest(request.Name, request.Permissions), cancellationToken);
    }

    public sealed record UpdateRoleCommand(string Id, string Name, IReadOnlyList<string> Permissions) : ICommand;

    public sealed class UpdateRoleCommandValidator : AbstractValidator<UpdateRoleCommand>
    {
        public UpdateRoleCommandValidator()
        {
            var allowed = Permissions.GetAllPermissions().ToHashSet();

            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Name).NotEmpty().Length(3, 200);
            RuleFor(x => x.Permissions)
                .NotEmpty()
                .Must(p => p is null || p.Distinct().Count() == p.Count)
                .WithMessage("Permissions cannot contain duplicates.")
                .Must(p => p is null || p.All(allowed.Contains))
                .WithMessage("One or more permissions are invalid.");
        }
    }

    internal sealed class UpdateRoleCommandHandler(IRoleManagementService roleService)
        : ICommandHandler<UpdateRoleCommand>
    {
        public Task<Result> Handle(UpdateRoleCommand request, CancellationToken cancellationToken) =>
            roleService.UpdateAsync(request.Id, new RoleRequest(request.Name, request.Permissions), cancellationToken);
    }

    public sealed record ToggleRoleStatusCommand(string Id) : ICommand;

    internal sealed class ToggleRoleStatusCommandHandler(IRoleManagementService roleService)
        : ICommandHandler<ToggleRoleStatusCommand>
    {
        public Task<Result> Handle(ToggleRoleStatusCommand request, CancellationToken cancellationToken) =>
            roleService.ToggleStatusAsync(request.Id, cancellationToken);
    }
}
