namespace Rawaq.Domain.Aftersales;

/// <summary>
/// The status of a review (spec 25 section 2.1). The API and the database write it kebab-case. <c>Pending</c>: the order was installed, no request was sent yet; <c>Requested</c>: the customer has the link;
/// <c>Submitted</c>: the customer rated; <c>Approved</c> and <c>Hidden</c>: the office moderated a submitted review (approved shows on the public site).
/// </summary>
public enum ReviewStatus
{
    Pending,
    Requested,
    Submitted,
    Approved,
    Hidden,
}
