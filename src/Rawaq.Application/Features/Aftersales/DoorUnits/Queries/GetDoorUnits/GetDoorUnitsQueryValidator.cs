using FluentValidation;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Queries.GetDoorUnits;

internal sealed class GetDoorUnitsQueryValidator : AbstractValidator<GetDoorUnitsQuery>
{
    public GetDoorUnitsQueryValidator() =>
        RuleFor(q => q.Filter.Warranty)
            .Must(v => string.IsNullOrEmpty(v) || DoorUnitFilter.WarrantyStates.Contains(v)).WithMessage("حالة الضمان: active أو expired.");
}
