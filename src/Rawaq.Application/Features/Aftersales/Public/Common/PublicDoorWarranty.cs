namespace Rawaq.Application.Features.Aftersales.Public.Common;

/// <summary>The warranty of a door on the public page: the months, the end day, whether it still holds and the days left.</summary>
public sealed record PublicDoorWarranty(int Months, DateOnly EndsOn, bool Active, int DaysLeft);
