using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;

namespace Rawaq.Application.Features.Operations.Tech.Commands.AddTechJobNote;

/// <summary>Spec 17 R6, R7: a field note on a job of the technician's teams (1 to 500 characters) with a <c>delivery</c> activity line; a replayed <c>Key</c> answers the note it made.</summary>
public sealed record AddTechJobNoteCommand(Guid JobId, string? Text, Guid? Key) : ICommand<TechWrite<FieldNoteResponse>>, ITransactionalCommand;
