using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Auth.Common;

namespace Rawaq.Application.Features.Identity.Auth.Queries.GetMe;

/// <summary>The signed-in user with role and effective permissions.</summary>
public sealed record GetMeQuery : IQuery<MeResponse>;
