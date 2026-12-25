namespace Rawaq.Api.Endpoints.Identity.Auth.StartMfaSetup;

public sealed record StartMfaSetupRequest(string Password, string? Code = null);
