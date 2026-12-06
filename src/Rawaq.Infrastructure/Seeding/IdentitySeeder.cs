using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The data part 01 starts with (spec 01 section 9). Always, idempotent by <c>code</c> / e-mail: the seven roles (never
/// overwritten once they exist, except that the system role is topped up to every permission) and, when the system has no
/// owner, one from <c>Seed:Owner:Email</c> and <c>Seed:Owner:Password</c> (production refuses to start without them).
/// Development only (<c>Seed:Demo=true</c>): the twelve demo users, with the password from <c>Seed:DemoPassword</c>.
/// No secret is ever written in code.
/// </summary>
public sealed partial class IdentitySeeder(
    ApplicationDbContext db,
    IDbLocks locks,
    IPasswordHasher hasher,
    IClock clock,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<IdentitySeeder> logger)
{
    private const string SeedLock = "identity:seed";

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var demo = configuration.GetValue<bool>("Seed:Demo");
        if (demo && environment.IsProduction())
        {
            throw new InvalidOperationException("Seed:Demo must not be enabled in production.");
        }

        var result = await db.InTransactionAsync(async token =>
        {
            await locks.AcquireAsync(SeedLock, token);
            await SeedRolesAsync(token);
            if (demo)
            {
                await SeedDemoUsersAsync(token);
            }

            await EnsureOwnerAsync(token);
            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Identity seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedRolesAsync(CancellationToken cancellationToken)
    {
        var existing = await db.Roles.Include(r => r.Permissions).ToDictionaryAsync(r => r.Code, cancellationToken);
        foreach (var seed in SeedRoleCatalog.Roles)
        {
            if (!existing.TryGetValue(seed.Code, out var role))
            {
                db.Roles.Add(Role.Create(seed.Code, seed.Name, seed.NameEn, seed.Description, seed.Color, seed.Permissions, seed.IsSystem));
            }
            else if (role.IsSystem && role.PermissionKeys.Count != Permissions.All.Count)
            {
                // A module was added since the last start: the system role holds it from now on.
                role.SetPermissions(Permissions.All);
                role.Touch(clock.UtcNow, null);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedDemoUsersAsync(CancellationToken cancellationToken)
    {
        var password = configuration["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Seed:DemoPassword must be set when Seed:Demo is true.");
        }

        var roles = await db.Roles.Include(r => r.Permissions).ToDictionaryAsync(r => r.Code, cancellationToken);
        var emails = await db.Users.Where(u => u.DeletedAt == null).Select(u => u.Email).ToListAsync(cancellationToken);
        var now = clock.UtcNow;
        var hash = hasher.Hash(password);
        var created = new List<(Guid Id, int DaysAgo)>();

        foreach (var seed in SeedDemoCatalog.Users.Where(s => !emails.Contains(s.Email)))
        {
            var user = User.Create(
                seed.Email, seed.Name, seed.NameEn, seed.Phone, seed.AvatarColor, roles[seed.RoleCode],
                seed.Department, seed.JobTitle, seed.Notes, seed.Status == UserStatus.Invited, hash, now);

            if (seed.Status != UserStatus.Invited)
            {
                user.SetMustChangePassword(false);
            }

            if (seed.LastLoginDaysAgo is { } days)
            {
                user.RegisterSuccessfulLogin(DaysAgo(now, days, seed.LastLoginHour));
            }

            switch (seed.Status)
            {
                case UserStatus.Suspended:
                    user.Suspend(seed.Notes ?? "إيقاف");
                    break;
                case UserStatus.Locked:
                    for (var i = 0; i < User.MaxFailedLogins; i++)
                    {
                        user.RegisterFailedLogin();
                    }

                    break;
            }

            user.SetMfa(seed.Mfa);
            foreach (var (permission, allow) in seed.Overrides ?? new Dictionary<string, bool>())
            {
                user.SeedOverride(permission, allow);
            }

            db.Users.Add(user);
            created.Add((user.Id, seed.CreatedDaysAgo));
        }

        await db.SaveChangesAsync(cancellationToken);

        // The save stamps CreatedAt with "now"; the demo data should look lived in.
        foreach (var (id, daysAgo) in created)
        {
            var at = DaysAgo(now, daysAgo, 9);
            await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.CreatedAt, at), cancellationToken);
        }
    }

    private async Task EnsureOwnerAsync(CancellationToken cancellationToken)
    {
        if (await db.Users.AnyAsync(u => u.DeletedAt == null && u.Role.IsSystem, cancellationToken))
        {
            return;
        }

        var email = configuration["Seed:Owner:Email"];
        var password = configuration["Seed:Owner:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            if (environment.IsProduction())
            {
                throw new InvalidOperationException(
                    "The system has no owner. Set Seed:Owner:Email and Seed:Owner:Password (environment variables Seed__Owner__Email and Seed__Owner__Password) for the first start.");
            }

            LogNoOwner(logger);
            return;
        }

        if (!EmailRules.IsValid(email))
        {
            throw new InvalidOperationException("Seed:Owner:Email is not a valid e-mail address.");
        }

        if (PasswordPolicy.FailedRules(password) is { Count: > 0 } failed)
        {
            throw new InvalidOperationException($"Seed:Owner:Password does not meet the password policy (missing: {string.Join(", ", failed)}).");
        }

        var role = await db.Roles.Include(r => r.Permissions).SingleAsync(r => r.IsSystem, cancellationToken);
        var owner = User.Create(email, "مالك النظام", "System Owner", string.Empty, role.Color, role, "الإدارة", "مالك النظام", null, false, hasher.Hash(password), clock.UtcNow);
        owner.SetMustChangePassword(false);
        db.Users.Add(owner);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A moment on a past day (never later than now, so "today 09:00" is not in the future early in the morning).</summary>
    private static DateTimeOffset DaysAgo(DateTimeOffset now, int days, int hour)
    {
        var at = new DateTimeOffset(now.UtcDateTime.Date.AddDays(-days).AddHours(hour), TimeSpan.Zero);
        return at > now ? now : at;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The system has no owner and Seed:Owner is not configured: nobody can sign in")]
    private static partial void LogNoOwner(ILogger logger);
}

public static class IdentitySeedingExtensions
{
    /// <summary>Seeds the roles, the first owner and (development) the demo users. Safe to run on every start.</summary>
    public static async Task SeedIdentityAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync(cancellationToken);
    }
}
