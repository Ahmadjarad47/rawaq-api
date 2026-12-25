using Microsoft.Extensions.Configuration;
using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Infrastructure.Authentication;

/// <summary><c>Mfa:Enforce</c>, on unless switched off (development and the tests do).</summary>
public sealed class MfaPolicy(IConfiguration configuration) : IMfaPolicy
{
    public bool Enforced { get; } = configuration.GetValue("Mfa:Enforce", true);
}
