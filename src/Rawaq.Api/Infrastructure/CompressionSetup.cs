using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// Brotli then Gzip (fastest level) for JSON, problem+json and CSV. <c>text/event-stream</c> is not in the list (compression would
/// buffer the stream), and <c>/api/v1/auth/*</c> is skipped by <see cref="UseRawaqCompression"/> (secret tokens, BREACH).
/// </summary>
public static class CompressionSetup
{
    public static IServiceCollection AddRawaqCompression(this IServiceCollection services)
    {
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ["application/json", "application/problem+json", "text/csv"];
        });
        services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        return services;
    }

    public static IApplicationBuilder UseRawaqCompression(this IApplicationBuilder app) =>
        app.UseWhen(
            context => !context.Request.Path.StartsWithSegments("/api/v1/auth", StringComparison.OrdinalIgnoreCase),
            branch => branch.UseResponseCompression());
}
