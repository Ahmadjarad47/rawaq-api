using System.Reflection;
using NetArchTest.Rules;

namespace Rawaq.ArchitectureTests;

/// <summary>
/// Guards the Clean Architecture dependency rule: dependencies only point inward
/// (Api -> Infrastructure -> Application -> Domain).
/// </summary>
public sealed class LayerDependencyTests
{
    private static readonly Assembly Domain = typeof(Domain.AssemblyReference).Assembly;
    private static readonly Assembly Application = typeof(Application.AssemblyReference).Assembly;
    private static readonly Assembly Infrastructure = typeof(Infrastructure.AssemblyReference).Assembly;

    private const string ApplicationNs = "Rawaq.Application";
    private const string InfrastructureNs = "Rawaq.Infrastructure";
    private const string ApiNs = "Rawaq.Api";

    /// <summary>ASP.NET Core namespaces that mean HTTP.</summary>
    private static readonly string[] WebNamespaces =
    [
        "Microsoft.AspNetCore.Http",
        "Microsoft.AspNetCore.Mvc",
        "Microsoft.AspNetCore.Routing",
        "Microsoft.AspNetCore.Builder",
        "Microsoft.AspNetCore.Hosting",
        "Microsoft.AspNetCore.Authentication",
        "Microsoft.AspNetCore.Authorization",
        "Microsoft.AspNetCore.Identity.EntityFrameworkCore",
    ];

    [Fact]
    public void Domain_does_not_depend_on_any_other_layer_or_framework()
    {
        var result = Types.InAssembly(Domain)
            .ShouldNot()
            .HaveDependencyOnAny([ApplicationNs, InfrastructureNs, ApiNs, "Mediator", "Microsoft.EntityFrameworkCore", .. WebNamespaces])
            .GetResult();

        Assert.True(result.IsSuccessful, Failures(result));
    }

    [Fact]
    public void Application_does_not_depend_on_Infrastructure_or_Api()
    {
        var result = Types.InAssembly(Application)
            .ShouldNot()
            .HaveDependencyOnAny([InfrastructureNs, ApiNs, "Npgsql", .. WebNamespaces])
            .GetResult();

        Assert.True(result.IsSuccessful, Failures(result));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_Api()
    {
        var result = Types.InAssembly(Infrastructure)
            .ShouldNot()
            .HaveDependencyOn(ApiNs)
            .GetResult();

        Assert.True(result.IsSuccessful, Failures(result));
    }

    [Fact]
    public void Handlers_are_sealed_and_named_Handler()
    {
        var result = Types.InAssembly(Application)
            .That()
            .AreClasses().And().ImplementInterface(typeof(Mediator.ICommandHandler<,>))
            .Or()
            .AreClasses().And().ImplementInterface(typeof(Mediator.IQueryHandler<,>))
            .Should()
            .BeSealed()
            .And()
            .HaveNameEndingWith("Handler", StringComparison.Ordinal)
            .GetResult();

        Assert.True(result.IsSuccessful, Failures(result));
    }

    [Fact]
    public void Handlers_are_internal()
    {
        var result = Types.InAssembly(Application)
            .That()
            .AreClasses().And().ImplementInterface(typeof(Mediator.ICommandHandler<,>))
            .Or()
            .AreClasses().And().ImplementInterface(typeof(Mediator.IQueryHandler<,>))
            .Should()
            .NotBePublic()
            .GetResult();

        Assert.True(result.IsSuccessful, Failures(result));
    }

    [Fact]
    public void Domain_and_Application_do_not_use_the_cache_or_redis_libraries_directly()
    {
        // Caching goes through ICacheService / IAfterCommit; only Infrastructure knows FusionCache and Redis.
        var domain = Types.InAssembly(Domain).ShouldNot().HaveDependencyOnAny(["ZiggyCreatures", "StackExchange.Redis"]).GetResult();
        var application = Types.InAssembly(Application).ShouldNot().HaveDependencyOnAny(["ZiggyCreatures", "StackExchange.Redis"]).GetResult();

        Assert.True(domain.IsSuccessful, Failures(domain));
        Assert.True(application.IsSuccessful, Failures(application));
    }

    private static string Failures(TestResult result) =>
        "Violations: " + string.Join(", ", result.FailingTypeNames ?? []);
}
