namespace Rawaq.Application.Features.Analytics.Hits.Common;

/// <summary>A stored hit in the shape of the stream's <c>hit</c> event (<c>at</c> in epoch milliseconds) plus the session id.</summary>
public sealed record HitResponse(string Id, long At, string Page, string Source, string Device, string Region, string Step, bool NewSession, string SessionId);
