namespace Rawaq.Application.Features.Identity.Auth.Commands.StartMfaSetup;

/// <summary>What the app needs: the QR code, or the secret typed by hand.</summary>
public sealed record MfaSetupResponse(string Secret, string OtpauthUri, string QrSvg);
