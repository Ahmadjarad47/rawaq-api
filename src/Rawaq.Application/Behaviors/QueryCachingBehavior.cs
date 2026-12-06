using System.Reflection;
using Mediator;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Behaviors;

/// <summary>
/// Serves <see cref="ICachedQuery"/> results from the two-level cache (single flight per key) and stores successful results
/// with the query's tags. A failed result is returned to the caller but never stored. Invalidation is by tag after a commit.
/// </summary>
public sealed class QueryCachingBehavior<TMessage, TResponse>(ICacheService cache)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : ICachedQuery, IMessage
    where TResponse : Result
{
    // Resolved once per closed generic type: Result<TValue> -> TValue, its Value getter and Result.Success<TValue>.
    private static readonly Type ValueType = typeof(TResponse).GenericTypeArguments.Single();

    private static readonly PropertyInfo ValueProperty = typeof(TResponse).GetProperty(nameof(Result<object>.Value))!;

    private static readonly MethodInfo SuccessFactory = typeof(Result)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(m => m.Name == nameof(Result.Success) && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
        .MakeGenericMethod(ValueType);

    private static readonly MethodInfo FailureFactory = typeof(Result)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(m => m.Name == nameof(Result.Failure) && m.IsGenericMethodDefinition)
        .MakeGenericMethod(ValueType);

    private static readonly MethodInfo GetOrSet = typeof(QueryCachingBehavior<TMessage, TResponse>)
        .GetMethod(nameof(GetOrSetAsync), BindingFlags.NonPublic | BindingFlags.Instance)!
        .MakeGenericMethod(ValueType);

    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        var task = (Task<TResponse>)GetOrSet.Invoke(this, [message, next, cancellationToken])!;
        return await task;
    }

    private async Task<TResponse> GetOrSetAsync<TValue>(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        var outcome = await cache.GetOrSetConditionalAsync<QueryOutcome<TValue>>(
            message.CacheKey,
            async token =>
            {
                var response = await next(message, token);
                return response.IsSuccess
                    ? new CacheResult<QueryOutcome<TValue>>(new QueryOutcome<TValue>((TValue)ValueProperty.GetValue(response)!, null))
                    : new CacheResult<QueryOutcome<TValue>>(new QueryOutcome<TValue>(default, response.Error), Store: false);
            },
            message.Tags,
            message.Duration,
            cancellationToken);

        return outcome.Error is { } error
            ? (TResponse)FailureFactory.Invoke(null, [error])!
            : (TResponse)SuccessFactory.Invoke(null, [outcome.Value])!;
    }
}
