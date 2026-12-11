using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Notifications.Queries.GetNotifications;

namespace Rawaq.Api.Endpoints.Messaging.Notifications.GetNotifications;

internal sealed class GetNotificationsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("notifications", async (bool? unread, string? kind, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetNotificationsQuery(unread, kind, page ?? 1, pageSize ?? 20), ct)).ToHttpResult())
            .RequireAuthorization()
            .WithTags(MessagingTags.Notifications)
            .WithSummary("تنبيهاتي (أي مستخدم داخل): unread، kind، page، pageSize ≤ 50")
            .WithDescription("كل مستخدم بيشوف اللي موجّه إله أو لصلاحية عنده هلق (الفحص وقت القراءة). الأحدث أولاً. كل صف: id, kind, severity (info|warn|bad), title{ar,en}, body{ar,en}, link, subjectType, subjectId, createdAt, read.");
}
