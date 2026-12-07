namespace Rawaq.Domain.Operations;

/// <summary>What a team does, and the kind of the jobs it takes: carry the order to the site (<c>delivery</c>) or fit the doors (<c>installation</c>).</summary>
public enum TeamKind
{
    Delivery,
    Installation,
}
