using Rawaq.Domain.Common;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// Turns a handler <see cref="Result"/> into an HTTP response (RFC 9457 problem details on failure).
/// Arabic titles and traceId are added centrally by <see cref="ProblemDetailsSetup"/>.
/// </summary>
public static class ResultExtensions
{
    public static IResult ToHttpResult(this Result result) =>
        result.IsSuccess ? Results.NoContent() : result.Error.ToProblem();

    public static IResult ToHttpResult<T>(this Result<T> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : result.Error.ToProblem();

    public static IResult ToCreatedResult<T>(this Result<T> result, Func<T, string> location) =>
        result.IsSuccess ? Results.Created(location(result.Value), result.Value) : result.Error.ToProblem();

    public static IResult ToProblem(this Error error)
    {
        var status = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
            ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
            ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
            ErrorType.Gone => StatusCodes.Status410Gone,
            _ => StatusCodes.Status422UnprocessableEntity,
        };

        return Results.Problem(
            detail: error.Description,
            statusCode: status,
            extensions: new Dictionary<string, object?>(error.Extensions ?? new Dictionary<string, object?>()) { ["code"] = error.Code });
    }
}
