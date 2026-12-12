using Rawaq.Domain.Operations;

namespace Rawaq.Api.Endpoints.Aftersales.Common;

/// <summary>Body of a schedule: the date, <c>am</c> or <c>pm</c>, and the team.</summary>
public sealed record ScheduleServiceTicketRequest(DateOnly? VisitDate, JobWindow? VisitWindow, Guid? TeamId);
