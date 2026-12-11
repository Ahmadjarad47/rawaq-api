using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.DeleteSurvey;

/// <summary>R17: deletes a draft or a cancelled survey with its openings (If-Match). <c>Survey.NotDeletable</c> (409) otherwise.</summary>
public sealed record DeleteSurveyCommand(Guid Id, uint ExpectedVersion) : ICommand;
