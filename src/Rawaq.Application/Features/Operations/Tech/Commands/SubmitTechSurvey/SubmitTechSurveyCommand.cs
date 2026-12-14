using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Application.Features.Operations.Tech.Common;

namespace Rawaq.Application.Features.Operations.Tech.Commands.SubmitTechSurvey;

/// <summary>Spec 17 R12, R6: submits a draft survey of the technician through the submit of part 21 (its R8) with If-Match; a replayed <c>Key</c> answers the survey as it is.</summary>
public sealed record SubmitTechSurveyCommand(Guid Id, uint ExpectedVersion, Guid? Key) : ICommand<TechWrite<SurveyResponse>>, ITransactionalCommand;
