using Rawaq.Application.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Api.Infrastructure;

/// <summary>Upsert responses: 201 with <c>Location</c> when the record was created, 200 when it was replaced, both with the new <c>ETag</c>.</summary>
public static class UpsertResults
{
    public static IResult ToUpsertResult<T>(this Result<Upserted<T>> result, HttpResponse response, Func<T, uint> version, Func<T, string> location)
    {
        if (result.IsFailure)
        {
            return result.Error.ToProblem();
        }

        var saved = result.Value;
        response.SetETag(version(saved.Value));
        return saved.Created ? Results.Created(location(saved.Value), saved.Value) : Results.Ok(saved.Value);
    }
}
