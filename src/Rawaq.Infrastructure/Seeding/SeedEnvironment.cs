using Microsoft.Extensions.Hosting;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>Demo data may only be seeded in Development (or the integration-test host); every other environment is refused.</summary>
internal static class SeedEnvironment
{
    public static bool AllowsDemoData(this IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Testing");
}
