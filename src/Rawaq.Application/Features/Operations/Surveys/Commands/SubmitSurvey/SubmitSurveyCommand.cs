using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.SubmitSurvey;

/// <summary>R8: submits a draft survey (If-Match): at least one opening and every opening inside the size limits of the settings. <c>Survey.NotDraft</c> (409), <c>Survey.NoOpenings</c> and <c>Survey.SizeOutOfRange</c> with the opening positions (422).</summary>
public sealed record SubmitSurveyCommand(Guid Id, uint ExpectedVersion) : ICommand<SurveyResponse>;
