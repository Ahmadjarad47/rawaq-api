using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechMe;

/// <summary>Spec 17 R1, R2: the signed-in technician, the active teams they work in, what they may do and the signature settings.</summary>
public sealed record GetTechMeQuery : IQuery<TechMeResponse>;
