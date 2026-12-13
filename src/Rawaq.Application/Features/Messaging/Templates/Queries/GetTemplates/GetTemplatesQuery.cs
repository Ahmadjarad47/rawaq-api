using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Templates.Common;

namespace Rawaq.Application.Features.Messaging.Templates.Queries.GetTemplates;

/// <summary>Every message template (customers.view or setup.view), by owning part then code. Read through the cache of the templates (tag <c>message-templates</c>).</summary>
public sealed record GetTemplatesQuery : IQuery<IReadOnlyList<TemplateResponse>>;
