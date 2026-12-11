using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.ConvertSurvey;

/// <summary>
/// R10 to R15: converts a submitted survey into quotes in one transaction (If-Match, needs <c>quotes.edit</c>). Every opening needs an active product and a colour (<c>Survey.OpeningIncomplete</c> with the
/// positions, 422). Identical openings (product, colour, size, accessories) become one line with the summed quantity; the server prices every line (spec 05 R7 to R9); more than 10 lines split into several quotes
/// of at most 10 lines, all with this survey. The quotes are <c>source = survey</c>, status <c>contacted</c>. A survey converts once (<c>Survey.AlreadyConverted</c>, 409).
/// </summary>
public sealed record ConvertSurveyCommand(Guid Id, uint ExpectedVersion) : ICommand<ConvertSurveyResponse>, ITransactionalCommand;
