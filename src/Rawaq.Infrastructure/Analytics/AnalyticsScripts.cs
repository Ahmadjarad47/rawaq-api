namespace Rawaq.Infrastructure.Analytics;

/// <summary>The three Lua scripts of the live state. They are atomic: a hit, a snapshot or a sample never sees half of another.</summary>
public static class AnalyticsScripts
{
    /// <summary>
    /// R5 and R7. KEYS: 1 views, 2 sessions, 3 pages, 4 sources, 5 devices, 6 regions, 7 funnel, 8 hourly, 9 uv, 10 session, 11 active, 12 stream.
    /// ARGV: 1 now (ms), 2 session ttl (s), 3 day ttl (s), 4 session id, 5 page, 6 source, 7 device, 8 region, 9 step, 10 hour (HH), 11 hit id, 12 stream max length.
    /// Returns 1 when the hit started a session, else 0.
    /// </summary>
    public static readonly RedisScript Hit = new("""
        local now = tonumber(ARGV[1])
        local isNew = redis.call('HSETNX', KEYS[10], 'first', ARGV[1]) == 1
        if isNew then
          redis.call('HSET', KEYS[10], 'last', ARGV[1], 'views', 1)
          redis.call('HINCRBY', KEYS[2], 'n', 1)
          redis.call('HINCRBY', KEYS[2], 'bounced', 1)
        else
          local last = tonumber(redis.call('HGET', KEYS[10], 'last')) or now
          local views = redis.call('HINCRBY', KEYS[10], 'views', 1)
          redis.call('HSET', KEYS[10], 'last', ARGV[1])
          if now > last then
            redis.call('HINCRBYFLOAT', KEYS[2], 'durSum', (now - last) / 1000)
          end
          if views == 2 then
            redis.call('HINCRBY', KEYS[2], 'bounced', -1)
          end
        end
        redis.call('EXPIRE', KEYS[10], tonumber(ARGV[2]))
        redis.call('HINCRBY', KEYS[1], 'n', 1)
        redis.call('HINCRBY', KEYS[8], 'v:' .. ARGV[10], 1)
        redis.call('HINCRBY', KEYS[3], ARGV[5], 1)
        redis.call('HINCRBY', KEYS[7], ARGV[9], 1)
        if isNew then
          redis.call('HINCRBY', KEYS[8], 's:' .. ARGV[10], 1)
          redis.call('HINCRBY', KEYS[4], ARGV[6], 1)
          redis.call('HINCRBY', KEYS[5], ARGV[7], 1)
          redis.call('HINCRBY', KEYS[6], ARGV[8], 1)
        end
        redis.call('PFADD', KEYS[9], ARGV[4])
        redis.call('ZADD', KEYS[11], now, ARGV[4])
        local json = string.format('{"id":"%s","at":%.0f,"page":"%s","source":"%s","device":"%s","region":"%s","step":"%s","newSession":%s}',
          ARGV[11], now, ARGV[5], ARGV[6], ARGV[7], ARGV[8], ARGV[9], isNew and 'true' or 'false')
        redis.call('XADD', KEYS[12], 'MAXLEN', '~', ARGV[12], '*', 'h', json, 'at', ARGV[1])
        for i = 1, 9 do
          if redis.call('TTL', KEYS[i]) < 0 then
            redis.call('EXPIRE', KEYS[i], tonumber(ARGV[3]))
          end
        end
        return isNew and 1 or 0
        """);

    /// <summary>
    /// R14. KEYS: 1 views, 2 sessions, 3 pages, 4 sources, 5 devices, 6 regions, 7 funnel, 8 hourly, 9 active, 10 activeHistory, 11 stream.
    /// ARGV: 1 now (ms), 2 active window (ms), 3 live window (ms), 4 feed size, 5 stream length, 6 bucket (ms).
    /// Returns { active, history (newest first), views, sessions, pages, sources, devices, regions, funnel, hourly, last stream id, feed (newest first), buckets (start, count, ...) }.
    /// One atomic call, so the counters and the stream position it reports belong together.
    /// </summary>
    public static readonly RedisScript Snapshot = new("""
        local now = tonumber(ARGV[1])
        redis.call('ZREMRANGEBYSCORE', KEYS[9], '-inf', now - tonumber(ARGV[2]))
        local active = redis.call('ZCARD', KEYS[9])
        local history = redis.call('LRANGE', KEYS[10], 0, 39)
        local entries = redis.call('XREVRANGE', KEYS[11], '+', '-', 'COUNT', ARGV[5])
        local windowStart = now - tonumber(ARGV[3])
        local feedMax = tonumber(ARGV[4])
        local bucketMs = tonumber(ARGV[6])
        local lastId = '0-0'
        local feed = {}
        local counts = {}
        local order = {}
        for i, entry in ipairs(entries) do
          if i == 1 then lastId = entry[1] end
          local fields = entry[2]
          local h = nil
          local at = nil
          for j = 1, #fields, 2 do
            if fields[j] == 'h' then h = fields[j + 1] elseif fields[j] == 'at' then at = tonumber(fields[j + 1]) end
          end
          if #feed < feedMax and h then feed[#feed + 1] = h end
          if at and at >= windowStart then
            local b = math.floor(at / bucketMs) * bucketMs
            if not counts[b] then counts[b] = 0; order[#order + 1] = b end
            counts[b] = counts[b] + 1
          elseif #feed >= feedMax then
            break
          end
        end
        local buckets = {}
        for _, b in ipairs(order) do
          buckets[#buckets + 1] = string.format('%.0f', b)
          buckets[#buckets + 1] = counts[b]
        end
        return {
          active, history,
          redis.call('HGETALL', KEYS[1]), redis.call('HGETALL', KEYS[2]), redis.call('HGETALL', KEYS[3]), redis.call('HGETALL', KEYS[4]),
          redis.call('HGETALL', KEYS[5]), redis.call('HGETALL', KEYS[6]), redis.call('HGETALL', KEYS[7]), redis.call('HGETALL', KEYS[8]),
          lastId, feed, buckets
        }
        """);

    /// <summary>
    /// R12. KEYS: 1 lock, 2 active, 3 history. ARGV: 1 owner, 2 now (ms), 3 lock ttl (ms), 4 active window (ms), 5 history length.
    /// Takes or renews the leader lock; the leader pushes the number of active sessions into the history and returns it, the others return -1.
    /// </summary>
    public static readonly RedisScript Sample = new("""
        local owner = redis.call('GET', KEYS[1])
        if owner == ARGV[1] then
          redis.call('PEXPIRE', KEYS[1], ARGV[3])
        elseif not owner then
          if not redis.call('SET', KEYS[1], ARGV[1], 'NX', 'PX', ARGV[3]) then return -1 end
        else
          return -1
        end
        redis.call('ZREMRANGEBYSCORE', KEYS[2], '-inf', tonumber(ARGV[2]) - tonumber(ARGV[4]))
        local active = redis.call('ZCARD', KEYS[2])
        redis.call('LPUSH', KEYS[3], active)
        redis.call('LTRIM', KEYS[3], 0, tonumber(ARGV[5]) - 1)
        return active
        """);
}
