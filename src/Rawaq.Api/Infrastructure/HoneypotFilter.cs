namespace Rawaq.Api.Infrastructure;

/// <summary>
/// R12: a request whose <c>website</c> field is filled is answered 204 and never reaches the handler (nothing is saved, no event), so the bot
/// cannot tell it was caught. Logged at Information. Add with <c>.AddEndpointFilter&lt;HoneypotFilter&gt;()</c> on an endpoint whose body is an
/// <see cref="IHoneypotRequest"/>.
/// </summary>
public sealed partial class HoneypotFilter(ILogger<HoneypotFilter> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var trapped = context.Arguments.OfType<IHoneypotRequest>().Any(r => !string.IsNullOrWhiteSpace(r.Website));
        if (!trapped)
        {
            return await next(context);
        }

        LogTrapped(logger, context.HttpContext.Request.Path.Value ?? string.Empty);
        return Results.NoContent();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Honeypot field filled on {Path}: request dropped silently")]
    private static partial void LogTrapped(ILogger logger, string path);
}
