using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Files;

namespace Rawaq.Infrastructure.Files;

/// <summary>
/// Part 15 topic and tags (spec 15 section 2.5): an attachment gives the topic <c>files</c> with the id of its OWNER (so an open gallery of that order, job or ticket reloads),
/// and the tags <c>files</c> and <c>files:{ownerId}</c>. The event carries nothing but that id.
/// </summary>
public sealed class FilesChangeMap : ChangeMap
{
    public FilesChangeMap() => Map<Attachment>("files", a => a.OwnerId);
}
