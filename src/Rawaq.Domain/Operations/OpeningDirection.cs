namespace Rawaq.Domain.Operations;

/// <summary>How an opening is hinged or slides (spec 21 section 2.2): kebab-case in the API and the database (<c>left-in</c>, <c>sliding</c>).</summary>
public enum OpeningDirection
{
    LeftIn,
    RightIn,
    LeftOut,
    RightOut,
    // The wire name is "double" (a two-leaf door), fixed by the spec.
#pragma warning disable CA1720
    Double,
#pragma warning restore CA1720
    Sliding,
}
