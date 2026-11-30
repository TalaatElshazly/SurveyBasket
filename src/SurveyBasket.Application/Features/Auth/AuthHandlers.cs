using FluentValidation;
using SurveyBasket.Application.Abstractions.Messaging;
using SurveyBasket.Application.Abstractions.Services;
using SurveyBasket.Application.Features.Auth.Contracts;
using SurveyBasket.Domain.Abstractions;

namespace SurveyBasket.Application.Features.Auth.Contracts
{
    public sealed record RegisterRequest(
        string FirstName,
        string LastName,
        string UserName,
        string Email,
        string Password);

    public sealed record LoginRequest(
        string Email,
        string Password);

    public sealed record RefreshTokenRequest(
        string Token,
        string RefreshToken);

    public sealed record RevokeTokenRequest(
        string RefreshToken);

    public sealed record AuthResponse(
        string Id,
        string Email,
        string UserName,
        string FirstName,
        string LastName,
        string Token,
        int ExpiresIn,
        string RefreshToken,
        DateTime RefreshTokenExpiration);
}

namespace SurveyBasket.Application.Features.Auth
{
    public sealed record RegisterUserCommand(
        string FirstName,
        string LastName,
        string UserName,
        string Email,
        string Password) : ICommand;

    public sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
    {
        public RegisterUserCommandValidator()
        {
            RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
            RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
            RuleFor(x => x.UserName).NotEmpty().Length(3, 100);
            RuleFor(x => x.Email).NotEmpty().EmailAddress();
            RuleFor(x => x.Password)
                .NotEmpty()
                .MinimumLength(8)
                .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
                .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
                .Matches("[0-9]").WithMessage("Password must contain at least one digit.")
                .Matches("[^a-zA-Z0-9]").WithMessage("Password must contain at least one special character.");
        }
    }

    internal sealed class RegisterUserCommandHandler(IAuthIdentityService authService)
        : ICommandHandler<RegisterUserCommand>
    {
        public Task<Result> Handle(RegisterUserCommand request, CancellationToken cancellationToken) =>
            authService.RegisterAsync(
                new RegisterRequest(request.FirstName, request.LastName, request.UserName, request.Email, request.Password),
                cancellationToken);
    }

    public sealed record LoginCommand(string Email, string Password) : ICommand<AuthResponse>;

    public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
    {
        public LoginCommandValidator()
        {
            RuleFor(x => x.Email).NotEmpty().EmailAddress();
            RuleFor(x => x.Password).NotEmpty();
        }
    }

    internal sealed class LoginCommandHandler(IAuthIdentityService authService)
        : ICommandHandler<LoginCommand, AuthResponse>
    {
        public Task<Result<AuthResponse>> Handle(LoginCommand request, CancellationToken cancellationToken) =>
            authService.LoginAsync(new LoginRequest(request.Email, request.Password), cancellationToken);
    }

    public sealed record RefreshTokenCommand(string Token, string RefreshToken) : ICommand<AuthResponse>;

    public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
    {
        public RefreshTokenCommandValidator()
        {
            RuleFor(x => x.Token).NotEmpty();
            RuleFor(x => x.RefreshToken).NotEmpty();
        }
    }

    internal sealed class RefreshTokenCommandHandler(IAuthIdentityService authService)
        : ICommandHandler<RefreshTokenCommand, AuthResponse>
    {
        public Task<Result<AuthResponse>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken) =>
            authService.RefreshTokenAsync(new RefreshTokenRequest(request.Token, request.RefreshToken), cancellationToken);
    }

    public sealed record RevokeTokenCommand(string RefreshToken) : ICommand;

    public sealed class RevokeTokenCommandValidator : AbstractValidator<RevokeTokenCommand>
    {
        public RevokeTokenCommandValidator()
        {
            RuleFor(x => x.RefreshToken).NotEmpty();
        }
    }

    internal sealed class RevokeTokenCommandHandler(IAuthIdentityService authService)
        : ICommandHandler<RevokeTokenCommand>
    {
        public Task<Result> Handle(RevokeTokenCommand request, CancellationToken cancellationToken) =>
            authService.RevokeTokenAsync(new RevokeTokenRequest(request.RefreshToken), cancellationToken);
    }
}
