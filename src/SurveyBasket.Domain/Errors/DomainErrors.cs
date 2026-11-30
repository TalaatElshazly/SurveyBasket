using SurveyBasket.Domain.Abstractions;

namespace SurveyBasket.Domain.Errors;

public static class PollErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Poll.NotFound", "No poll was found with the given ID.");

    public static readonly Error DuplicatedTitle =
        Error.Conflict("Poll.DuplicatedTitle", "Another poll with the same title already exists.");

    public static readonly Error NotAvailableForVoting =
        Error.NotFound("Poll.NotAvailableForVoting", "This poll is either unpublished, not yet started, or already ended.");
}

public static class QuestionErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Question.NotFound", "No question was found with the given ID.");

    public static readonly Error DuplicatedContent =
        Error.Conflict("Question.DuplicatedContent", "Another question with the same content already exists in this poll.");
}

public static class VoteErrors
{
    public static readonly Error DuplicatedVote =
        Error.Conflict("Vote.DuplicatedVote", "This user has already submitted a vote for this poll.");

    public static readonly Error InvalidQuestions =
        Error.Validation("Vote.InvalidQuestions", "Submitted answers must cover all active questions in this poll with valid options.");
}

public static class UserErrors
{
    public static readonly Error InvalidCredentials =
        Error.Unauthorized("User.InvalidCredentials", "Invalid email or password.");

    public static readonly Error DisabledUser =
        Error.Forbidden("User.DisabledUser", "Your account is disabled. Please contact your administrator.");

    public static readonly Error LockedOut =
        Error.Locked("User.LockedOut", "Your account is temporarily locked due to multiple failed login attempts.");

    public static readonly Error EmailNotConfirmed =
        Error.Unauthorized("User.EmailNotConfirmed", "Email is not confirmed. Please verify your email first.");

    public static readonly Error InvalidTokens =
        Error.Unauthorized("User.InvalidTokens", "Invalid access token or refresh token.");

    public static readonly Error DuplicatedEmail =
        Error.Conflict("User.DuplicatedEmail", "Another user with the same email already exists.");

    public static readonly Error DuplicatedUserName =
        Error.Conflict("User.DuplicatedUserName", "Another user with the same username already exists.");

    public static readonly Error NotFound =
        Error.NotFound("User.NotFound", "No user was found with the given ID.");

    public static readonly Error InvalidRoles =
        Error.Validation("User.InvalidRoles", "One or more specified roles are invalid.");
}

public static class RoleErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Role.NotFound", "No role was found with the given ID.");

    public static readonly Error DuplicatedRole =
        Error.Conflict("Role.DuplicatedRole", "Another role with the same name already exists.");

    public static readonly Error InvalidPermissions =
        Error.Validation("Role.InvalidPermissions", "One or more specified permissions are invalid.");
}
