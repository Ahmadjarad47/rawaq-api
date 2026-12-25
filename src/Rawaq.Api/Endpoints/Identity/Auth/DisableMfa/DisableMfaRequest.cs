namespace Rawaq.Api.Endpoints.Identity.Auth.DisableMfa;

public sealed record DisableMfaRequest(string Password, string Code);
