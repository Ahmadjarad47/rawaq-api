using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Lookups.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Commands.CreateLookup;

internal sealed class CreateLookupCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateLookupCommand, LookupResponse>
{
    public async ValueTask<Result<LookupResponse>> Handle(CreateLookupCommand command, CancellationToken cancellationToken)
    {
        var draft = command.Draft;
        var valid = Lookup.Validate(draft);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        var taken = await db.Lookups.Where(l => l.Kind == draft.Kind).Select(l => l.Code).ToListAsync(cancellationToken);
        string code;
        if (draft.Code is { } given)
        {
            code = given.Trim();
            if (taken.Contains(code, StringComparer.Ordinal))
            {
                return LookupErrors.CodeTaken;
            }
        }
        else
        {
            code = LookupCode.Make([draft.NameEn, draft.NameAr], taken);
        }

        if (await db.EnsureReferencesAsync(draft, cancellationToken) is { IsFailure: true } missing)
        {
            return missing.Error;
        }

        var created = Lookup.Create(draft, code);
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.Lookups.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.ToResponse();
    }
}
