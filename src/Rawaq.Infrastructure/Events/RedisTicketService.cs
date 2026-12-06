using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Infrastructure.Caching;
using StackExchange.Redis;

namespace Rawaq.Infrastructure.Events;

/// <summary>
/// Tickets are 32 random bytes (base64url) stored as <c>rawaq:v1:sse-ticket:{t}</c> for 60 seconds and consumed with
/// <c>GETDEL</c>, so each one works once. A ticket issued for another scope is consumed and refused.
/// </summary>
public sealed class RedisTicketService(IConnectionMultiplexer redis) : IEventTicketService
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    public async Task<string> IssueAsync(Guid userId, Guid? sessionId, string scope, CancellationToken cancellationToken)
    {
        var ticket = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var value = JsonSerializer.Serialize(new TicketInfo(userId, sessionId, scope));
        await redis.GetDatabase().StringSetAsync(Key(ticket), value, Lifetime);
        return ticket;
    }

    public async Task<TicketInfo?> RedeemAsync(string ticket, string scope, CancellationToken cancellationToken)
    {
        if (ticket.Length is 0 or > 128)
        {
            return null;
        }

        var value = await redis.GetDatabase().StringGetDeleteAsync(Key(ticket));
        if (value.IsNullOrEmpty)
        {
            return null;
        }

        var info = JsonSerializer.Deserialize<TicketInfo>((string)value!);
        return info is not null && info.Scope == scope ? info : null;
    }

    private static string Key(string ticket) => $"{CachingSetup.KeyPrefix}sse-ticket:{ticket}";
}
