namespace Rawaq.Domain.Operations;

/// <summary>The four steps of the production line, in order (the front end <c>STATION_KINDS</c>).</summary>
public enum StationKind
{
    Cutting,
    Assembly,
    Finishing,
    Packing,
}
