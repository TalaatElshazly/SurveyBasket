using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SurveyBasket.Domain.Abstractions;

namespace SurveyBasket.Api.Common;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute(string permission) : AuthorizeAttribute(permission);

public static class ResultExtensions
{
    public static ObjectResult ToProblem(this Result result)
    {
        if (result.IsSuccess)
        {
            throw new InvalidOperationException("Cannot convert a successful result to a ProblemDetails response.");
        }

        var statusCode = result.Error.StatusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = GetTitle(result.Error.Type),
            Type = GetRfcType(statusCode)
        };

        if (result.Error is ValidationError validationError)
        {
            problemDetails.Detail = validationError.Description;
            problemDetails.Extensions["errors"] = validationError.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(x => x.ErrorMessage).ToArray());
        }
        else
        {
            problemDetails.Extensions["errors"] = new[]
            {
                new
                {
                    result.Error.Code,
                    result.Error.Description
                }
            };
        }

        return new ObjectResult(problemDetails)
        {
            StatusCode = statusCode
        };
    }

    private static string GetTitle(ErrorType errorType) => errorType switch
    {
        ErrorType.Validation => "Bad Request",
        ErrorType.Unauthorized => "Unauthorized",
        ErrorType.Forbidden => "Forbidden",
        ErrorType.NotFound => "Not Found",
        ErrorType.Conflict => "Conflict",
        ErrorType.Locked => "Locked",
        _ => "Internal Server Error"
    };

    private static string GetRfcType(int statusCode) => statusCode switch
    {
        400 => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.1",
        401 => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.2",
        403 => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.4",
        404 => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.5",
        409 => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.10",
        423 => "https://datatracker.ietf.org/doc/html/rfc4918#section-11.3",
        _ => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.6.1"
    };
}
