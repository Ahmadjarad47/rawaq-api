using Rawaq.Domain.Aftersales;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>A row of the review list. <c>NoPhone</c> is true when the customer has no usable phone, so the request cannot go out (R3).</summary>
public sealed record ReviewListItem(
    Guid Id,
    Guid OrderId,
    string OrderNo,
    string CustomerName,
    string? TeamName,
    ReviewStatus Status,
    int? Rating,
    string? Comment,
    bool ConsentPublish,
    DateTimeOffset? RequestedAt,
    DateTimeOffset? SubmittedAt,
    bool NoPhone);
