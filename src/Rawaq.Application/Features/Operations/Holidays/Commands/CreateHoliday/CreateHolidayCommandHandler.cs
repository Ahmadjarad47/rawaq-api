using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Holidays.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Holidays.Commands.CreateHoliday;

internal sealed class CreateHolidayCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<CreateHolidayCommand, HolidayResponse>
{
    public async ValueTask<Result<HolidayResponse>> Handle(CreateHolidayCommand command, CancellationToken cancellationToken)
    {
        var created = Holiday.Create(new HolidayDraft(command.Date, command.Name, command.NameEn));
        if (created.IsFailure)
        {
            return created.Error;
        }

        // The unique index ux_holidays_day is the last guard; a race there answers the generic duplicate conflict.
        var day = created.Value.Day;
        if (await db.Holidays.AnyAsync(h => h.Day == day, cancellationToken))
        {
            return HolidayErrors.Duplicate;
        }

        db.Holidays.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return HolidayResponse.From(created.Value);
    }
}
