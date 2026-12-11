namespace Rawaq.Application.Features.Aftersales.DoorUnits.Commands.RotateDoorUnitToken;

/// <summary>The new public URL of a door and the version of the unit after the change (the ETag).</summary>
public sealed record RotatedDoorToken(string PublicUrl, uint Version);
