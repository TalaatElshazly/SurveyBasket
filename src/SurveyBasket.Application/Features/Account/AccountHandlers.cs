using FluentValidation;
using SurveyBasket.Application.Abstractions.Messaging;
using SurveyBasket.Application.Abstractions.Services;
using SurveyBasket.Application.Features.Account.Contracts;
using SurveyBasket.Domain.Abstractions;

namespace SurveyBasket.Application.Features.Account.Contracts
{
    public sealed record UserProfileResponse(
        string Email,
        string UserName,
        string FirstName,
        string LastName);

    public sealed record UpdateProfileRequest(
        string FirstName,
        string LastName);

    public sealed record ChangePasswordRequest(
        string CurrentPassword,
        string NewPassword);
}

namespace SurveyBasket.Application.Features.Account
{
    public sealed record GetUserProfileQuery(string UserId) : IQuery<UserProfileResponse>;

    internal sealed class GetUserProfileQueryHandler(IAccountService accountService)
        : IQueryHandler<GetUserProfileQuery, UserProfileResponse>
    {
        public Task<Result<UserProfileResponse>> Handle(GetUserProfileQuery request, CancellationToken cancellationToken) =>
            accountService.GetProfileAsync(request.UserId, cancellationToken);
    }

    public sealed record UpdateUserProfileCommand(string UserId, string FirstName, string LastName) : ICommand;

    public sealed class UpdateUserProfileCommandValidator : AbstractValidator<UpdateUserProfileCommand>
    {
        public UpdateUserProfileCommandValidator()
        {
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.FirstName).NotEmpty().Length(2, 100);
            RuleFor(x => x.LastName).NotEmpty().Length(2, 100);
        }
    }

    internal sealed class UpdateUserProfileCommandHandler(IAccountService accountService)
        : ICommandHandler<UpdateUserProfileCommand>
    {
        public Task<Result> Handle(UpdateUserProfileCommand request, CancellationToken cancellationToken) =>
            accountService.UpdateProfileAsync(
                request.UserId,
                new UpdateProfileRequest(request.FirstName, request.LastName),
                cancellationToken);
    }

    public sealed record ChangePasswordCommand(string UserId, string CurrentPassword, string NewPassword) : ICommand;

    public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
    {
        public ChangePasswordCommandValidator()
        {
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.CurrentPassword).NotEmpty();
            RuleFor(x => x.NewPassword)
                .NotEmpty()
                .MinimumLength(8)
                .NotEqual(x => x.CurrentPassword)
                .WithMessage("New password cannot be the same as the current password.")
                .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
                .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
                .Matches("[0-9]").WithMessage("Password must contain at least one digit.")
                .Matches("[^a-zA-Z0-9]").WithMessage("Password must contain at least one special character.");
        }
    }

    internal sealed class ChangePasswordCommandHandler(IAccountService accountService)
        : ICommandHandler<ChangePasswordCommand>
    {
        public Task<Result> Handle(ChangePasswordCommand request, CancellationToken cancellationToken) =>
            accountService.ChangePasswordAsync(
                request.UserId,
                new ChangePasswordRequest(request.CurrentPassword, request.NewPassword),
                cancellationToken);
    }
}
