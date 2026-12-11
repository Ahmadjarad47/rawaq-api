using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Messaging.Messages.Common;

namespace Rawaq.Application.Features.Messaging.Messages.Queries.GetMessages;

/// <summary>The outbound messages log, newest first (customers.view). Filters: status, channel, template, customer, subject, <c>Q</c> (name or digits of the phone), and the queued day range (Kuwait days, both ends included). Not cached.</summary>
public sealed record GetMessagesQuery(
    string? Status, string? Channel, string? TemplateCode, Guid? CustomerId, string? SubjectType, Guid? SubjectId, string? Q, DateOnly? From, DateOnly? To, int Page = 1, int PageSize = 50)
    : IQuery<PagedList<MessageListItem>>;
