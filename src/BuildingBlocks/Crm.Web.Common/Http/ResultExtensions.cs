using Crm.SharedKernel.Results;
using Microsoft.AspNetCore.Http;

namespace Crm.Web.Common.Http;

/// <summary>Maps a <see cref="Result"/> to an HTTP response. Failures become RFC 9457 problem details.</summary>
public static class ResultExtensions
{
    public static IResult ToHttp<T>(this Result<T> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : result.Error.ToProblem();

    public static IResult ToHttp(this Result result) =>
        result.IsSuccess ? Results.NoContent() : result.Error.ToProblem();

    public static IResult ToProblem(this Error error)
    {
        var (status, title) = error.Type switch
        {
            ErrorType.Validation => (StatusCodes.Status400BadRequest, "The request is not valid"),
            ErrorType.Unauthorized => (StatusCodes.Status401Unauthorized, "Sign-in required"),
            ErrorType.Forbidden => (StatusCodes.Status403Forbidden, "Not allowed"),
            ErrorType.NotFound => (StatusCodes.Status404NotFound, "Not found"),
            ErrorType.Conflict => (StatusCodes.Status409Conflict, "Not possible right now"),
            ErrorType.TooManyRequests => (StatusCodes.Status429TooManyRequests, "Too many attempts"),
            _ => (StatusCodes.Status500InternalServerError, "Something went wrong"),
        };

        var extensions = new Dictionary<string, object?> { ["code"] = error.Code };
        if (error.Details is { Count: > 0 })
        {
            extensions["errors"] = error.Details;
        }

        return Results.Problem(detail: error.Message, statusCode: status, title: title, extensions: extensions);
    }
}
