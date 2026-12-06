using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.SetForcePasswordChange;

/// <summary>Turns the forced password change on or off (R16 applies while it is on).</summary>
public sealed record SetForcePasswordChangeCommand(Guid Id, bool Value, uint ExpectedVersion) : ICommand<UserDetail>, ITransactionalCommand;
