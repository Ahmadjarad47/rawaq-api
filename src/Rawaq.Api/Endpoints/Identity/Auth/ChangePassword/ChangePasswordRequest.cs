namespace Rawaq.Api.Endpoints.Identity.Auth.ChangePassword;

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
