namespace Rawaq.Domain.MasterData;

/// <summary>The door size limits the public quote accepts, in centimetres.</summary>
public sealed record SizeLimits(int MinW, int MaxW, int MinH, int MaxH);
