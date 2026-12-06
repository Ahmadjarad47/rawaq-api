namespace Rawaq.Application.Features.Identity.Auth.Common;

/// <summary>The role of a user as the front end needs it next to the user (<c>role.system</c> replaces the old <c>id === 'owner'</c> test).</summary>
public sealed record RoleSummary(Guid Id, string Code, string Name, string NameEn, string Color, bool System);
