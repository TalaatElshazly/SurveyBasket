using FluentValidation;
using SurveyBasket.Application.Abstractions.Messaging;
using SurveyBasket.Application.Abstractions.Services;
using SurveyBasket.Application.Features.Users.Contracts;
using SurveyBasket.Domain.Abstractions;

namespace SurveyBasket.Application.Features.Users.Contracts
{
    public sealed record UserResponse(
        string Id,
        string FirstName,
        string LastName,
        string Email,
        bool IsDisabled,
        IReadOnlyList<string> Roles);

    public sealed record CreateUserRequest(
        string FirstName,
        string LastName,
        string Email,
        string Password,
        IReadOnlyList<string> Roles);

    public sealed record UpdateUserRequest(
        string FirstName,
        string LastName,
        string Email,
        IReadOnlyList<string> Roles);
}

namespace SurveyBasket.Application.Features.Users
{
    public sealed record GetAllUsersQuery : IQuery<IReadOnlyList<UserResponse>>;

    internal sealed class GetAllUsersQueryHandler(IUserManagementService userService)
        : IQueryHandler<GetAllUsersQuery, IReadOnlyList<UserResponse>>
    {
        public async Task<Result<IReadOnlyList<UserResponse>>> Handle(GetAllUsersQuery request, CancellationToken cancellationToken) =>
            Result.Success(await userService.GetAllAsync(cancellationToken));
    }

    public sealed record GetUserByIdQuery(string Id) : IQuery<UserResponse>;

    internal sealed class GetUserByIdQueryHandler(IUserManagementService userService)
        : IQueryHandler<GetUserByIdQuery, UserResponse>
    {
        public Task<Result<UserResponse>> Handle(GetUserByIdQuery request, CancellationToken cancellationToken) =>
            userService.GetByIdAsync(request.Id, cancellationToken);
    }

    public sealed record CreateUserCommand(
        string FirstName,
        string LastName,
        string Email,
        string Password,
        IReadOnlyList<string> Roles) : ICommand<UserResponse>;

    public sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
    {
        public CreateUserCommandValidator()
        {
            RuleFor(x => x.FirstName).NotEmpty().Length(2, 100);
            RuleFor(x => x.LastName).NotEmpty().Length(2, 100);
            RuleFor(x => x.Email).NotEmpty().EmailAddress();
            RuleFor(x => x.Password)
                .NotEmpty()
                .MinimumLength(8)
                .Matches("[A-Z]")
                .Matches("[a-z]")
                .Matches("[0-9]")
                .Matches("[^a-zA-Z0-9]");
            RuleFor(x => x.Roles)
                .NotEmpty()
                .Must(r => r is null || r.Distinct(StringComparer.OrdinalIgnoreCase).Count() == r.Count)
                .WithMessage("Roles cannot contain duplicates.");
        }
    }

    internal sealed class CreateUserCommandHandler(IUserManagementService userService)
        : ICommandHandler<CreateUserCommand, UserResponse>
    {
        public Task<Result<UserResponse>> Handle(CreateUserCommand request, CancellationToken cancellationToken) =>
            userService.CreateAsync(
                new CreateUserRequest(request.FirstName, request.LastName, request.Email, request.Password, request.Roles),
                cancellationToken);
    }

    public sealed record UpdateUserCommand(
        string Id,
        string FirstName,
        string LastName,
        string Email,
        IReadOnlyList<string> Roles) : ICommand;

    public sealed class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
    {
        public UpdateUserCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.FirstName).NotEmpty().Length(2, 100);
            RuleFor(x => x.LastName).NotEmpty().Length(2, 100);
            RuleFor(x => x.Email).NotEmpty().EmailAddress();
            RuleFor(x => x.Roles)
                .NotEmpty()
                .Must(r => r is null || r.Distinct(StringComparer.OrdinalIgnoreCase).Count() == r.Count)
                .WithMessage("Roles cannot contain duplicates.");
        }
    }

    internal sealed class UpdateUserCommandHandler(IUserManagementService userService)
        : ICommandHandler<UpdateUserCommand>
    {
        public Task<Result> Handle(UpdateUserCommand request, CancellationToken cancellationToken) =>
            userService.UpdateAsync(
                request.Id,
                new UpdateUserRequest(request.FirstName, request.LastName, request.Email, request.Roles),
                cancellationToken);
    }

    public sealed record ToggleUserStatusCommand(string Id) : ICommand;

    internal sealed class ToggleUserStatusCommandHandler(IUserManagementService userService)
        : ICommandHandler<ToggleUserStatusCommand>
    {
        public Task<Result> Handle(ToggleUserStatusCommand request, CancellationToken cancellationToken) =>
            userService.ToggleStatusAsync(request.Id, cancellationToken);
    }

    public sealed record UnlockUserCommand(string Id) : ICommand;

    internal sealed class UnlockUserCommandHandler(IUserManagementService userService)
        : ICommandHandler<UnlockUserCommand>
    {
        public Task<Result> Handle(UnlockUserCommand request, CancellationToken cancellationToken) =>
            userService.UnlockAsync(request.Id, cancellationToken);
    }
}
