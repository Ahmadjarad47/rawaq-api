using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.SetPermissionOverride;

/// <summary><c>perm</c> is a key like <c>orders.delete</c>; <c>state</c> is <c>inherit</c>, <c>allow</c> or <c>deny</c>.</summary>
public sealed record SetPermissionOverrideRequest(string Perm, OverrideState State);
