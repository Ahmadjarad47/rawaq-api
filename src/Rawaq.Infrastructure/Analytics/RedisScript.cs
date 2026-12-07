using StackExchange.Redis;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>A Lua script run with <c>EVALSHA</c> (one round trip); the first call after a Redis restart loads it again (<c>EVAL</c>).</summary>
public sealed class RedisScript(string body)
{
#pragma warning disable CA5350 // Redis names a cached script by its SHA-1 (EVALSHA): an identifier, not a security control.
    private readonly byte[] _sha = System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(body));
#pragma warning restore CA5350

    public async Task<RedisResult> RunAsync(IDatabase db, RedisKey[] keys, RedisValue[] values)
    {
        try
        {
            return await db.ScriptEvaluateAsync(_sha, keys, values);
        }
        catch (RedisServerException ex) when (ex.Message.Contains("NOSCRIPT", StringComparison.Ordinal))
        {
            return await db.ScriptEvaluateAsync(body, keys, values);
        }
    }
}
