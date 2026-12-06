using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Rawaq.Api.Endpoints;
using Rawaq.Api.Endpoints.People.Auth.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application;
using Rawaq.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, logger) => logger.ReadFrom.Configuration(context.Configuration));

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

// Enums travel as kebab-case text, the same as the front end's string unions and the database (on-hold, in-production).
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower, allowIntegerValues: false)));

builder.Services.AddArabicProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "RAWAQ API";
    document.Info.Description = "روابط نظام RAWAQ. كل جزء من النظام مجموعة مستقلة. "
        + "كل الروابط تحتاج Authorization: Bearer <accessToken> من POST /api/v1/auth/login. "
        + "قراءة سجل واحد ترجع ETag، والتعديل والحذف يطلبان If-Match بنفس القيمة.";

    document.Components ??= new OpenApiComponents();
    document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
    };
    document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }];
    return Task.CompletedTask;
}));
builder.Services.AddEndpoints(typeof(Program).Assembly);

// Behind a reverse proxy (Caddy in docker-compose.prod.yml) the client IP and scheme come from X-Forwarded-*.
// The proxy's address inside the Docker network is not fixed, so known proxies are cleared; this is safe only
// because the API port is not published and every request reaches it through the proxy.
var behindProxy = builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled");
if (behindProxy)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

// Spec 01 §5: brute-force protection on sign-in and refresh, per client IP.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(SessionCookie.RateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPerMinute", 10),
            Window = TimeSpan.FromMinutes(1),
        }));
});

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.Services.ApplyMigrationsAsync();
}

if (app.Configuration.GetValue<bool>("Seed:OnStartup"))
{
    await app.Services.SeedDatabaseAsync(app.Configuration);
}

if (behindProxy)
{
    app.UseForwardedHeaders();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi();
    app.MapScalarApiReference("/docs", options => options
        .WithTitle("RAWAQ API")
        .AddPreferredSecuritySchemes("Bearer"));
}

app.MapHealthChecks("/health");

// Everything under /api/v1 needs a signed-in employee unless an endpoint says AllowAnonymous.
var api = app.MapGroup("/api/v1").RequireAuthorization();
app.MapEndpoints(api);

await app.RunAsync();

/// <summary>Exposed for integration tests (WebApplicationFactory).</summary>
public partial class Program;
