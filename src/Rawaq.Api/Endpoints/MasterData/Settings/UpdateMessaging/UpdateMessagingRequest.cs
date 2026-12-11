namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateMessaging;

/// <summary>Messaging settings (part 18, R21): the hour of the daily tasks (0..23, Kuwait), the digest switches and the customer message language (<c>ar</c>|<c>en</c>).</summary>
public sealed record UpdateMessagingRequest(int DailyTasksHour, bool DigestEnabled, bool DigestEmail, string CustomerMessageLang);
