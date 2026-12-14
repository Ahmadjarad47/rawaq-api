using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Holidays.Common;

namespace Rawaq.Application.Features.Operations.Holidays.Commands.CreateHoliday;

/// <summary>Spec 16 R12: a public holiday on a day (one per day, <c>Holiday.Duplicate</c>), with an Arabic name (80) and an optional English one.</summary>
public sealed record CreateHolidayCommand(DateOnly? Date, string? Name, string? NameEn) : ICommand<HolidayResponse>;
