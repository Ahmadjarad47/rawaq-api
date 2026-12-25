using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.SetUserMfa;

/// <summary>R23: on = the person must use two-step sign-in; off = reset it (a lost phone). Only they can link an app.</summary>
public sealed record SetUserMfaCommand(Guid Id, bool Enabled, uint ExpectedVersion) : ICommand<UserDetail>, ITransactionalCommand;
