namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>What the signed-in technician may do (from the permissions): move jobs and write notes (<c>delivery.edit</c>), see visits (<c>aftersales.view</c>), complete them (<c>aftersales.edit</c>).</summary>
public sealed record TechCan(bool EditJobs, bool ViewVisits, bool EditVisits);
