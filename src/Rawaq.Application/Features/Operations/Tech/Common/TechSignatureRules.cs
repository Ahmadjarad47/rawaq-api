namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>Spec 15 R14 as the phone needs it: whether a delivery or an installation job needs the customer's signature before it is done.</summary>
public sealed record TechSignatureRules(bool Delivery, bool Installation);
