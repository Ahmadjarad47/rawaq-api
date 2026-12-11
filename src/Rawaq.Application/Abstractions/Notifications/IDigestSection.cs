namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>A section of the morning digest (R18). Sections are built in <see cref="Order"/>; an empty one returns null and is left out.</summary>
public interface IDigestSection
{
    /// <summary>The stable code of the section.</summary>
    string Code { get; }

    /// <summary>Where it sits in the digest (ascending).</summary>
    int Order { get; }

    /// <summary>The block for the business day <paramref name="day"/>, or null when there is nothing to say.</summary>
    Task<DigestBlock?> BuildAsync(DateOnly day, CancellationToken ct);
}
