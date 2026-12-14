using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;

namespace Rawaq.Application.Features.Operations.Tech.Commands.AddTechVisitNote;

/// <summary>Spec 17 R6, R7: a field note on a service visit of the technician's teams with a <c>service</c> activity line; a replayed <c>Key</c> answers the note it made.</summary>
public sealed record AddTechVisitNoteCommand(Guid TicketId, string? Text, Guid? Key) : ICommand<TechWrite<FieldNoteResponse>>, ITransactionalCommand;
