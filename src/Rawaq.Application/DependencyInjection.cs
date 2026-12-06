using System.Globalization;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Behaviors;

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

        return services;
    }
}
