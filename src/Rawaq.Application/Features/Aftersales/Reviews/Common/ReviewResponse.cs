using Rawaq.Domain.Aftersales;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>One review as the office reads it, with the private link (<c>PublicUrl</c>) the customer got. <c>Version</c> is the ETag. The customer's phone is never in it.</summary>
public sealed record ReviewResponse(
    Guid Id,
    Guid OrderId,
    string OrderNo,
    Guid CustomerId,
    string CustomerName,
    Guid? TeamId,
    string? TeamName,
    ReviewStatus Status,
    DateOnly InstalledOn,
    DateTimeOffset? RequestedAt,
    int RequestCount,
    DateOnly? ExpiresOn,
    int? Rating,
    string? Comment,
    string? DisplayName,
    bool ConsentPublish,
    string? City,
    string? Family,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ModeratedAt,
    string? ModerationNote,
    bool NoPhone,
    string PublicUrl,
    uint Version);
