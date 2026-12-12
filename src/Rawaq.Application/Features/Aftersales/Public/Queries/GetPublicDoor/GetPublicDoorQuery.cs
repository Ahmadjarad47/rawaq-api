using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.Public.Common;

namespace Rawaq.Application.Features.Aftersales.Public.Queries.GetPublicDoor;

/// <summary>R5, R6: the public page of the door that owns <c>Token</c>. An unknown token and an inactive unit answer the same <c>DoorUnit.NotFound</c>. Never cached (it shows the live ticket).</summary>
public sealed record GetPublicDoorQuery(string Token) : IQuery<PublicDoorResponse>;
