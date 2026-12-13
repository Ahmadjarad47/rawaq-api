namespace Rawaq.Application.Features.Aftersales.Public.Commands.CreatePublicServiceRequest;

/// <summary>The answer of a public service request: the ticket number and whether it is an existing live ticket the request was added to (R8) instead of a new one.</summary>
public sealed record PublicServiceRequestResponse(string TicketNo, bool Existing);
