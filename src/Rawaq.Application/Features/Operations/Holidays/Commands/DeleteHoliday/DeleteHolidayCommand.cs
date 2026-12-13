using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Operations.Holidays.Commands.DeleteHoliday;

/// <summary>Spec 16: removes a public holiday (If-Match). Nothing refers to it: the jobs on that day stay.</summary>
public sealed record DeleteHolidayCommand(Guid Id, uint ExpectedVersion) : ICommand;
