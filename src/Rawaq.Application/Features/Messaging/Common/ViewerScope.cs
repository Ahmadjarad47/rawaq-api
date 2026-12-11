namespace Rawaq.Application.Features.Messaging.Common;

/// <summary>Who is reading and what they may see.</summary>
internal sealed record ViewerScope(Guid UserId, string[] Permissions);
