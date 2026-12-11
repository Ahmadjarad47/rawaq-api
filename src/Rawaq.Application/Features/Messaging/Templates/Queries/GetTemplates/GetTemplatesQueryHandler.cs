using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Messaging.Templates.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Messaging.Templates.Queries.GetTemplates;

internal sealed class GetTemplatesQueryHandler(TemplateStore templates) : IQueryHandler<GetTemplatesQuery, IReadOnlyList<TemplateResponse>>
{
    public async ValueTask<Result<IReadOnlyList<TemplateResponse>>> Handle(GetTemplatesQuery query, CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<TemplateResponse>>([.. (await templates.AllAsync(cancellationToken)).Select(TemplateResponse.From)]);
}
