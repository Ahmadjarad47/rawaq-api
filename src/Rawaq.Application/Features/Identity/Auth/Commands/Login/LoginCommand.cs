using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Auth.Common;

namespace Rawaq.Application.Features.Identity.Auth.Commands.Login;

/// <summary>Signs in with e-mail and password and starts a session (spec 01 R1 to R5).</summary>
public sealed record LoginCommand(string Email, string Password, string? UserAgent) : ICommand<SessionResult>;
