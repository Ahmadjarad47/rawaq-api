using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateContact;

/// <summary>Sets the contact details shown on the public site.</summary>
public sealed record UpdateContactCommand(ContactInfo Contact, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
