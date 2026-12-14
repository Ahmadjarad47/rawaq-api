using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.Public.Common;

namespace Rawaq.Application.Features.Aftersales.Public.Queries.GetPublicDoor;

/// <summary>R5, R6, R22: the public page of the door that owns <c>Token</c>. An unknown token answers <c>DoorUnit.NotFound</c>; an inactive door still answers, with <c>active</c> false and <c>canRequest</c> false. Never cached (it shows the live ticket).</summary>
public sealed record GetPublicDoorQuery(string Token) : IQuery<PublicDoorResponse>;
