using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.CancelSurvey;

/// <summary>R16: cancels a draft or a submitted survey (If-Match). <c>Survey.NotCancellable</c> (409) otherwise.</summary>
public sealed record CancelSurveyCommand(Guid Id, uint ExpectedVersion) : ICommand<SurveyResponse>;
