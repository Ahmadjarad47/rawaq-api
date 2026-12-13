using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Rawaq.Domain.Identity;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>Turns a permission key (or several joined by <c>|</c>, any one is enough) used as a policy name into a policy, so no policy has to be registered by hand.</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName) =>
        policyName.Split('|').All(Permissions.IsKnown)
            ? new AuthorizationPolicyBuilder().RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(policyName)).Build()
            : await base.GetPolicyAsync(policyName);
}
