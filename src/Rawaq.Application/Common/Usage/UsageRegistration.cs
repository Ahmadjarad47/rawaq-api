using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Common.Usage;

public static class UsageRegistration
{
    /// <summary>Registers a lookup usage counter under both <c>IUsageCounter&lt;LookupRef&gt;</c> (delete) and <c>ILookupUsageCounter</c> (usage screen).</summary>
    public static IServiceCollection AddLookupUsageCounter<TCounter>(this IServiceCollection services)
        where TCounter : class, ILookupUsageCounter
    {
        services.AddScoped<TCounter>();
        services.AddScoped<ILookupUsageCounter>(sp => sp.GetRequiredService<TCounter>());
        services.AddScoped<IUsageCounter<LookupRef>>(sp => sp.GetRequiredService<TCounter>());
        return services;
    }
}
