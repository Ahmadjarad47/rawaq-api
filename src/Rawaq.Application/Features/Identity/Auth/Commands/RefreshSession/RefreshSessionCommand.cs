using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Auth.Common;

namespace Rawaq.Application.Features.Identity.Auth.Commands.RefreshSession;

/// <summary>Rotates the refresh token (read from the cookie) into a new access token and a new refresh token (R21).</summary>
public sealed record RefreshSessionCommand(string RefreshToken) : ICommand<SessionResult>;
