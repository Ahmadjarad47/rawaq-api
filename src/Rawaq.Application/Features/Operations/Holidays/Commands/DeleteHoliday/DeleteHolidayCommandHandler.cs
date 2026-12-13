using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Holidays.Commands.DeleteHoliday;

internal sealed class DeleteHolidayCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<DeleteHolidayCommand>
{
    public async ValueTask<Result> Handle(DeleteHolidayCommand command, CancellationToken cancellationToken)
    {
        var holiday = await db.Holidays.FirstOrDefaultAsync(h => h.Id == command.Id, cancellationToken);
        if (holiday is null)
        {
            return HolidayErrors.NotFound;
        }

        if (!holiday.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        db.Holidays.Remove(holiday);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
