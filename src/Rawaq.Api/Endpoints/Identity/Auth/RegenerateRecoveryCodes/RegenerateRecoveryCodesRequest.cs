namespace Rawaq.Api.Endpoints.Identity.Auth.RegenerateRecoveryCodes;

public sealed record RegenerateRecoveryCodesRequest(string Password, string Code);
