namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>Every part registers its templates with one implementation; at start-up the missing ones are added (an admin's edit is never overwritten, R6).</summary>
public interface IMessageTemplateSource
{
    /// <summary>The templates of this part.</summary>
    IEnumerable<TemplateDefinition> Templates { get; }
}
