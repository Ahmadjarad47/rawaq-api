using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Inspections.Common;

namespace Rawaq.Application.Features.Operations.Inspections.Queries.GetInspectionById;

/// <summary>One inspection with its results and their labels (the labels of stopped items too). Not cached: it is read once per click.</summary>
public sealed record GetInspectionByIdQuery(Guid Id) : IQuery<InspectionResponse>;
