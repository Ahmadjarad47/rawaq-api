using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Holidays.Common;

/// <summary>A public holiday (spec 16 R12). <c>Version</c> is the ETag.</summary>
public sealed record HolidayResponse(Guid Id, DateOnly Date, string Name, string? NameEn, uint Version)
{
    public static HolidayResponse From(Holiday h) => new(h.Id, h.Day, h.Name, h.NameEn, h.Version);
}
