using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Templates.Common;

namespace Rawaq.Application.Features.Messaging.Templates.Queries.PreviewTemplate;

/// <summary>Renders a template in one language with the given variables (the missing ones get sample values). <c>BodyAr</c>/<c>BodyEn</c> preview an unsaved draft instead of the stored text.</summary>
public sealed record PreviewTemplateQuery(string Code, string Lang, IReadOnlyDictionary<string, string>? Vars, string? BodyAr, string? BodyEn) : IQuery<PreviewResponse>;
