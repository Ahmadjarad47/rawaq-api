namespace Rawaq.Api.Endpoints.Sales.Quotes.Common;

/// <summary>
/// A partial update (spec 22 R4): a field that is absent from the JSON stays as it is, <c>followUpAt: null</c> clears the follow-up. The setters tell the endpoint which fields came,
/// because the JSON binder calls a setter only for a property that is in the body (null included).
/// </summary>
public sealed class UpdateFollowUpRequest
{
    private DateOnly? _followUpAt;
    private DateOnly? _validUntil;

    public bool FollowUpAtSet { get; private set; }

    public bool ValidUntilSet { get; private set; }

    public DateOnly? FollowUpAt
    {
        get => _followUpAt;
        set
        {
            _followUpAt = value;
            FollowUpAtSet = true;
        }
    }

    public DateOnly? ValidUntil
    {
        get => _validUntil;
        set
        {
            _validUntil = value;
            ValidUntilSet = true;
        }
    }
}
