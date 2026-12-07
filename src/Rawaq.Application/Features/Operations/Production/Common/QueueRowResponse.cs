namespace Rawaq.Application.Features.Operations.Production.Common;

/// <summary>An order in the queue: its doors, due date, when it starts and is estimated to finish, how many calendar days late that is, and its progress.</summary>
public sealed record QueueRowResponse(
    Guid OrderId,
    string OrderNo,
    string CustomerName,
    int Doors,
    DateOnly DueDate,
    DateOnly StartDate,
    DateOnly EtaDate,
    int LateByDays,
    int Progress,
    int Stage);
