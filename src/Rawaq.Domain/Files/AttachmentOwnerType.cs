namespace Rawaq.Domain.Files;

/// <summary>
/// The kind of record an attachment belongs to (spec 15 section 2.1). The API and the database write it kebab-case (<c>service-ticket</c>, <c>survey-opening</c>, <c>contract-project</c>).
/// There is no foreign key: the owner is checked when a file is attached (R3), the protected deletes count the attachments (R13) and the daily clean-up sweeps the rest (R17).
/// </summary>
public enum AttachmentOwnerType
{
    Order,
    Job,
    ServiceTicket,
    DoorUnit,
    Survey,
    SurveyOpening,
    Review,
    Customer,
    Quote,
    ContractProject,
}
