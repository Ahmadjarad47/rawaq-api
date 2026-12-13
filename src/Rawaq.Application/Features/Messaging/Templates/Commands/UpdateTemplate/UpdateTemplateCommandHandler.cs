using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Messaging.Templates.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Templates.Commands.UpdateTemplate;

internal sealed class UpdateTemplateCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<UpdateTemplateCommand, TemplateResponse>
{
    public async ValueTask<Result<TemplateResponse>> Handle(UpdateTemplateCommand command, CancellationToken cancellationToken)
    {
        var template = await db.MessageTemplates.FirstOrDefaultAsync(t => t.Code == command.Code, cancellationToken);
        if (template is null)
        {
            return MessageErrors.TemplateNotFound;
        }

        if (!template.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (template.Update(command.BodyAr, command.BodyEn, command.EmailSubjectAr, command.EmailSubjectEn, command.WhatsappTemplateName, command.Active) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return TemplateResponse.From(TemplateSnapshot.From(template));
    }
}
