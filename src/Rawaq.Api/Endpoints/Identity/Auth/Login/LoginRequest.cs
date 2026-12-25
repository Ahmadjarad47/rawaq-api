namespace Rawaq.Api.Endpoints.Identity.Auth.Login;

public sealed record LoginRequest(string Email, string Password, string? Code = null);
