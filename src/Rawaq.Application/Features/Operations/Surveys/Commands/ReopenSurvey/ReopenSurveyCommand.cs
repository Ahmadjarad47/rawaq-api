using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.ReopenSurvey;

/// <summary>R9: sends a submitted survey back to draft (If-Match), before the conversion. <c>Survey.NotSubmitted</c> (409) otherwise.</summary>
public sealed record ReopenSurveyCommand(Guid Id, uint ExpectedVersion) : ICommand<SurveyResponse>;
