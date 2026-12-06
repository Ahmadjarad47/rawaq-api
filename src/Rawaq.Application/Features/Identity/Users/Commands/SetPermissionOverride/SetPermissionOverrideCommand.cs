using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Commands.SetPermissionOverride;

/// <summary>R11, R12, R22: sets one per-user permission exception (inherit clears it).</summary>
public sealed record SetPermissionOverrideCommand(Guid Id, string Permission, OverrideState State, uint ExpectedVersion)
    : ICommand<UserDetail>, ITransactionalCommand;
