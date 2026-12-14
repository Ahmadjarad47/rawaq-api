using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// The technician app writes (spec 17 R6): the optional <c>Idempotency-Key</c> header (a uuid, 400 <c>Tech.KeyInvalid</c> otherwise) and the answers, which carry <c>Idempotent-Replay: true</c> when
/// the key was already used for the same write (200, nothing done again).
/// </summary>
public static class TechResults
{
    public const string KeyHeader = "Idempotency-Key";
    public const string ReplayHeader = "Idempotent-Replay";

    /// <summary>The key, null when the header is absent; false (with the problem) when it is not a uuid.</summary>
    public static bool TryReadIdempotencyKey(this HttpRequest request, out Guid? key, out IResult? problem)
    {
        key = null;
        problem = null;
        var header = request.Headers[KeyHeader].ToString().Trim();
        if (header.Length == 0)
        {
            return true;
        }

        if (Guid.TryParse(header, out var parsed) && parsed != Guid.Empty)
        {
            key = parsed;
            return true;
        }

        problem = TechErrors.KeyInvalid.ToProblem();
        return false;
    }

    /// <summary>200 with the record and its ETag (and the replay header on a replay).</summary>
    public static IResult ToTechResult<T>(this Result<TechWrite<T>> result, HttpResponse response, Func<T, uint> version)
    {
        if (result.IsFailure)
        {
            return result.Error.ToProblem();
        }

        response.SetETag(version(result.Value.Value));
        MarkReplay(response, result.Value.Replayed);
        return Results.Ok(result.Value.Value);
    }

    /// <summary>201 for a new record, 200 (with the replay header) for one an earlier request with the same key made; no ETag (notes are never edited).</summary>
    public static IResult ToTechCreatedResult<T>(this Result<TechWrite<T>> result, HttpResponse response, Func<T, string> location)
    {
        if (result.IsFailure)
        {
            return result.Error.ToProblem();
        }

        MarkReplay(response, result.Value.Replayed);
        return result.Value.Replayed ? Results.Ok(result.Value.Value) : Results.Created(location(result.Value.Value), result.Value.Value);
    }

    private static void MarkReplay(HttpResponse response, bool replayed)
    {
        if (replayed)
        {
            response.Headers[ReplayHeader] = "true";
        }
    }
}
