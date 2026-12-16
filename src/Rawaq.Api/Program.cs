using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi;
using Rawaq.Api.Cli;
using Rawaq.Api.Endpoints;
using Rawaq.Api.Infrastructure;
using Rawaq.Application;
using Rawaq.Infrastructure;
using Rawaq.Infrastructure.Seeding;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, logger) => logger.ReadFrom.Configuration(context.Configuration).WriteToSentryWhenEnabled(context.Configuration));

// Part 26: Sentry only when Sentry:Dsn is set.
builder.WebHost.UseRawaqSentry(builder.Configuration);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

// Enums travel as kebab-case text, the same as the front end's string unions and the database (on-hold, in-production).
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower, allowIntegerValues: false)));

builder.Services.AddArabicProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddRawaqCompression();
builder.Services.AddRawaqRateLimiting(builder.Configuration);
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "RAWAQ API";
    document.Info.Description = "روابط نظام رواق. كل جزء من النظام مجموعة مستقلة. "
        + "كل الروابط تحتاج Authorization: Bearer <accessToken> إلا العامة منها. "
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

// Behind a reverse proxy (the compose network) the client IP and scheme come from X-Forwarded-*, but only from trusted networks:
// ForwardedHeaders:KnownNetworks (CIDR list, default: loopback and the private ranges) and ForwardedHeaders:ForwardLimit (default 1).
var behindProxy = builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled");
if (behindProxy)
{
    string[] defaultNetworks = ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "127.0.0.0/8", "::1/128"];
    var networks = builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() is { Length: > 0 } configured
        ? configured
        : defaultNetworks;
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = builder.Configuration.GetValue("ForwardedHeaders:ForwardLimit", 1);
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        foreach (var network in networks)
        {
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network.Trim()));
        }
    });
}

var app = builder.Build();

// Part 28 (spec section 2.6): `files migrate …` is a one-off command run with this image. It runs as soon as the services exist, and before everything below: it needs no database
// migration or seeding (it only reads files.attachments), and nothing listens nor any background service starts. Its exit code is the process's. Any other `files …` (a typo) exits 2
// with the usage too, rather than starting the API.
if (FilesCommand.IsFor(args))
{
    return await FilesCommand.RunAsync(app.Services, args);
}

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.Services.ApplyMigrationsAsync();

    // Roles, the first owner (Seed:Owner) and, in development, the demo users (Seed:Demo). Idempotent.
    await app.Services.SeedIdentityAsync();
    await app.Services.SeedMasterDataAsync();
    await app.Services.SeedCatalogAsync();
    await app.Services.SeedCrmAsync();
    await app.Services.SeedSalesAsync();
    await app.Services.SeedOrdersAsync();
    await app.Services.SeedProjectsAsync();
    await app.Services.SeedInventoryAsync();
    await app.Services.SeedOperationsAsync();
    await app.Services.SeedSurveysAsync();
    await app.Services.SeedMessagingAsync();
    await app.Services.SeedMarginWatchAsync();
    await app.Services.SeedQuoteFollowUpAsync();
    await app.Services.SeedAftersalesAsync();
    await app.Services.SeedReviewsAsync();
}

if (behindProxy)
{
    app.UseForwardedHeaders();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseRawaqSecurityHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();
app.UseRawaqCompression();
app.UseAuthentication();
app.UsePasswordChangeGate();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference("/docs", options => options
        .WithTitle("RAWAQ API")
        .AddPreferredSecuritySchemes("Bearer")).AllowAnonymous();
}

app.MapRawaqHealth();

// Everything under /api/v1 needs a signed-in user unless an endpoint says AllowAnonymous.
var api = app.MapGroup("/api/v1").RequireAuthorization();
app.MapEndpoints(api);

await app.RunAsync();
return 0;

/// <summary>Exposed for integration tests (WebApplicationFactory).</summary>
public partial class Program;
