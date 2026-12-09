using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Identity.Auth.Commands.ChangePassword;

/// <summary>R13/R14: the user picks a new password. Clears the forced-change flag and ends their other sessions. Not an ITransactionalCommand: a wrong current password is a failure that must still be saved (it counts as a failed sign-in).</summary>
public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : ICommand;
