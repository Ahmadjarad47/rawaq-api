namespace Rawaq.Api.Infrastructure;

/// <summary>
/// Refuses a public write whose declared body is above <see cref="MaxBytes"/> (32 KB) with <c>413</c> problem+json. Kestrel enforces the same limit
/// while reading (the endpoint also carries <c>RequestSizeLimit</c> metadata), which covers a chunked body without a length.
/// </summary>
public sealed class BodySizeLimitFilter : IEndpointFilter
{
    public const int MaxBytes = 32 * 1024;

    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        if (context.HttpContext.Request.ContentLength > MaxBytes)
        {
            return ValueTask.FromResult<object?>(Results.Problem(
                detail: "حجم الطلب أكبر من المسموح (32 كيلوبايت).",
                statusCode: StatusCodes.Status413PayloadTooLarge,
                extensions: new Dictionary<string, object?> { ["code"] = "Request.TooLarge" }));
        }

        return next(context);
    }
}
