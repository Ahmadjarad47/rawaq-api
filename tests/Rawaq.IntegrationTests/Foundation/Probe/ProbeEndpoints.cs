using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Rawaq.Api.Endpoints;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Behaviors;
using Rawaq.Application.Common.Pagination;
using Rawaq.Domain.Common;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.IntegrationTests.Foundation.Probe;

public sealed record ProbeItemRequest(string Name, string? Secret);

/// <summary>
/// Test-only routes under <c>/api/v1/probe</c>, mapped from the test project (never part of the API). They are the smallest
/// stand-ins for what a real part's endpoints do, so each foundation rule is exercised through real HTTP.
/// </summary>
public sealed class ProbeEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var probe = app.MapGroup("probe");

        probe.MapPost("items", async (ProbeItemRequest request, ApplicationDbContext db, HttpResponse response, CancellationToken ct) =>
        {
            var item = new ProbeItem { Name = request.Name, Secret = request.Secret ?? string.Empty };
            db.Set<ProbeItem>().Add(item);
            await db.SaveChangesAsync(ct);
            return Result.Success(new ProbeItemDto(item.Id, item.Name, item.Version))
                .ToCreatedETagResult(response, r => r.Version, r => $"/api/v1/probe/items/{r.Id}");
        });

        probe.MapGet("items/{id:guid}", async (Guid id, ApplicationDbContext db, HttpResponse response, CancellationToken ct) =>
        {
            var item = await db.Set<ProbeItem>().AsNoTracking().SingleOrDefaultAsync(i => i.Id == id, ct);
            Result<ProbeItemDto> result = item is null
                ? Error.NotFound("Probe.NotFound", "العنصر غير موجود.")
                : new ProbeItemDto(item.Id, item.Name, item.Version);
            return result.ToETagResult(response, r => r.Version);
        });

        probe.MapPut("items/{id:guid}", async (Guid id, ProbeItemRequest request, ApplicationDbContext db, HttpRequest http, HttpResponse response, CancellationToken ct) =>
        {
            if (http.ReadIfMatch(out var problem) is not { } expected)
            {
                return problem!;
            }

            var item = await db.Set<ProbeItem>().SingleOrDefaultAsync(i => i.Id == id, ct);
            Result<ProbeItemDto> result;
            if (item is null)
            {
                result = Error.NotFound("Probe.NotFound", "العنصر غير موجود.");
            }
            else if (!item.HasVersion(expected))
            {
                result = Error.StaleVersion;
            }
            else
            {
                item.Name = request.Name;
                db.Entry(item).Property(i => i.Name).IsModified = true;
                await db.SaveChangesAsync(ct);
                result = new ProbeItemDto(item.Id, item.Name, item.Version);
            }

            return result.ToETagResult(response, r => r.Version);
        });

        probe.MapPost("items/bulk", async (int count, ApplicationDbContext db, CancellationToken ct) =>
        {
            db.Set<ProbeItem>().AddRange(Enumerable.Range(0, count).Select(i => new ProbeItem { Name = $"bulk-{i}" }));
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        probe.MapPost("orders", async (ProbeItemRequest request, ApplicationDbContext db, CancellationToken ct) =>
        {
            var item = new ProbeOrder { Name = request.Name };
            db.Set<ProbeOrder>().Add(item);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { item.Id });
        });

        probe.MapGet("quotes", () => Results.Ok(new { ok = true })).RequireAuthorization("quotes.view");

        probe.MapPost("restricted", async (ProbeItemRequest request, ApplicationDbContext db, CancellationToken ct) =>
        {
            var item = new ProbeRestricted { Name = request.Name };
            db.Set<ProbeRestricted>().Add(item);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { item.Id });
        });

        // A cached list, through the real QueryCachingBehavior (the query declares key, tags and duration).
        probe.MapGet("items", async (string bucket, ApplicationDbContext db, ICacheService cache, CancellationToken ct) =>
        {
            var behavior = new QueryCachingBehavior<ProbeListQuery, Result<ProbeList>>(cache);
            var result = await behavior.Handle(new ProbeListQuery(bucket), async (_, token) =>
            {
                ProbeCounters.Hit(bucket);
                var items = await db.Set<ProbeItem>().AsNoTracking().OrderBy(i => i.Name)
                    .Select(i => new ProbeItemDto(i.Id, i.Name, i.Version)).ToListAsync(token);
                return Result.Success(new ProbeList(items, items.Count));
            }, ct);
            return result.ToHttpResult();
        });

        probe.MapGet("items/page", async (string? after, int? limit, ApplicationDbContext db, CancellationToken ct) =>
        {
            var page = await db.Set<ProbeItem>().AsNoTracking().ToCursorPageAsync(after, limit, i => i.CreatedAt, i => i.Id, ct);
            return page.IsFailure
                ? page.Error.ToProblem()
                : Results.Ok(new CursorPage<ProbeItemDto>(
                    [.. page.Value.Items.Select(i => new ProbeItemDto(i.Id, i.Name, i.Version))], page.Value.NextCursor, page.Value.HasMore));
        });

        // ITransactionalCommand through the real TransactionBehavior: saves, then fails, so everything must roll back.
        probe.MapPost("items/fail", async (ProbeItemRequest request, ApplicationDbContext db, CancellationToken ct) =>
        {
            var behavior = new TransactionBehavior<ProbeFailCommand, Result>(db);
            var result = await behavior.Handle(new ProbeFailCommand(request.Name), async (command, token) =>
            {
                db.Set<ProbeItem>().Add(new ProbeItem { Name = command.Name });
                await db.SaveChangesAsync(token);
                return Result.Failure(Error.Conflict("Probe.Failed", "فشل الأمر بعد الحفظ."));
            }, ct);
            return result.ToHttpResult();
        });

        // S4.11: an activity line written in an ITransactionalCommand that then fails: nothing may remain (no line, no event).
        probe.MapPost("activity-fail", async (ApplicationDbContext db, IActivityLog activity, CancellationToken ct) =>
        {
            var behavior = new TransactionBehavior<ProbeFailCommand, Result>(db);
            var result = await behavior.Handle(new ProbeFailCommand("activity"), async (_, token) =>
            {
                activity.Write(Rawaq.Domain.Crm.ActivityKind.Order, ActivityTexts.OrderCreated("ORD-2026-99999"), new ActivitySubject("orders", Guid.NewGuid(), "ORD-2026-99999"));
                await db.SaveChangesAsync(token);
                return Result.Failure(Error.Conflict("Probe.Failed", "فشل الأمر بعد الحفظ."));
            }, ct);
            return result.ToHttpResult();
        });

        probe.MapPost("activity-ok", async (ApplicationDbContext db, IActivityLog activity, CancellationToken ct) =>
        {
            activity.Write(Rawaq.Domain.Crm.ActivityKind.Payment, ActivityTexts.PaymentAdded("ORD-2026-99998", 12.5m), new ActivitySubject("orders", Guid.NewGuid(), "ORD-2026-99998"));
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        probe.MapPost("numbers/{scope}", async (string scope, bool? rollback, ApplicationDbContext db, INumberAllocator numbers, CancellationToken ct) =>
        {
            long number = 0;
            var result = await db.InTransactionAsync(async token =>
            {
                number = await numbers.NextAsync(scope, 0, token);
                return rollback == true ? Result.Failure(Error.Conflict("Probe.Rollback", "تراجع.")) : Result.Success();
            }, ct);
            return result.IsSuccess ? Results.Ok(new { number }) : result.Error.ToProblem();
        });

        probe.MapPost("validate", async (ProbeValidateCommand command, CancellationToken ct) =>
        {
            var behavior = new ValidationBehavior<ProbeValidateCommand, Result>([new ProbeValidateCommandValidator()]);
            var result = await behavior.Handle(command, (_, _) => ValueTask.FromResult(Result.Success()), ct);
            return result.ToHttpResult();
        });

        probe.MapGet("boom", () =>
        {
            throw new InvalidOperationException("secret internal detail");
#pragma warning disable CS0162
            return Results.Ok();
#pragma warning restore CS0162
        });

        probe.MapPost("login", () => Results.Ok()).AllowAnonymous().RequireRateLimiting(RateLimitPolicies.Login);

        probe.MapGet("public", (HttpContext http) =>
                Result.Success(new { site = "rawaq", items = Enumerable.Range(0, 50).Select(i => $"item-{i}").ToArray() }).ToPublicCachedResult(http))
            .AllowAnonymous();
    }
}
