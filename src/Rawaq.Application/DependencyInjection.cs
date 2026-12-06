using System.Globalization;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Behaviors;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Mediator is source generated: handlers are discovered at compile time, no reflection at runtime.
        // Pipeline order (outer -> inner): logging -> validation -> transaction -> query caching -> handler.
        services.AddMediator((Mediator.MediatorOptions options) =>
        {
            options.ServiceLifetime = ServiceLifetime.Scoped;
            options.Assemblies = [typeof(AssemblyReference)];
            options.PipelineBehaviors =
            [
                typeof(LoggingBehavior<,>),
                typeof(ValidationBehavior<,>),
                typeof(TransactionBehavior<,>),
                typeof(QueryCachingBehavior<,>),
            ];
        });

        // Default FluentValidation messages in Arabic, whatever the server culture is.
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("ar");

        services.AddValidatorsFromAssembly(typeof(AssemblyReference).Assembly, ServiceLifetime.Scoped, includeInternalTypes: true);

        // Identity (part 01): shared guards and the session revoker used by several commands.
        services.AddScoped<UserGuards>();
        services.AddScoped<SessionRevoker>();

        return services;
    }
}
