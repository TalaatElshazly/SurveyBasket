namespace SurveyBasket.Domain.Abstractions;

public enum ErrorType
{
    None = 0,
    Failure = 1,
    Validation = 2,
    NotFound = 3,
    Conflict = 4,
    Unauthorized = 5,
    Forbidden = 6,
    Locked = 7
}

public record Error(string Code, string Description, ErrorType Type = ErrorType.Failure)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.None);
    public static readonly Error NullValue = new("General.NullValue", "A null value was provided.", ErrorType.Validation);

    public int StatusCode => Type switch
    {
        ErrorType.Validation => 400,
        ErrorType.Unauthorized => 401,
        ErrorType.Forbidden => 403,
        ErrorType.NotFound => 404,
        ErrorType.Conflict => 409,
        ErrorType.Locked => 423,
        ErrorType.None => 200,
        _ => 500
    };

    public static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);
    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);
    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);
    public static Error Unauthorized(string code, string description) => new(code, description, ErrorType.Unauthorized);
    public static Error Forbidden(string code, string description) => new(code, description, ErrorType.Forbidden);
    public static Error Locked(string code, string description) => new(code, description, ErrorType.Locked);
    public static Error Failure(string code, string description) => new(code, description, ErrorType.Failure);
}

public sealed record FieldValidationError(string PropertyName, string ErrorMessage);

public sealed record ValidationError(IReadOnlyList<FieldValidationError> Errors)
    : Error("Validation.General", "One or more validation errors occurred.", ErrorType.Validation);
