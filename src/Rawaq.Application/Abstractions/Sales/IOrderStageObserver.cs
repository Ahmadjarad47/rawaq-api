using Rawaq.Domain.Sales;

namespace Rawaq.Application.Abstractions.Sales;

/// <summary>
/// A part that reacts when an order's stage really changes (spec 19 section 2.4; part 25 uses the same contract). <c>OrderStageService.MoveAsync</c> calls every registered observer (register as many as needed,
/// <c>services.AddScoped&lt;IOrderStageObserver, X&gt;()</c>) after the aggregate moved and the <c>stage</c> activity line was added, so every road that changes the stage (an installation job done, the stage endpoint,
/// a quality result) passes through here.
/// <para>
/// The call happens <b>inside the caller's transaction</b> with the order lock already held and the order tracked: an observer adds its own entities to the context and must never call <c>SaveChanges</c> (the caller
/// saves everything in one go, so a failure leaves nothing behind). It is not called when the stage did not change. A failure (an exception) rolls the whole stage change back, so an observer should only throw
/// for a programming error. Observers run one after the other in registration order and must be idempotent, because an order can pass through the same stage again (back to stage 4, forward to 5).
/// </para>
/// </summary>
public interface IOrderStageObserver
{
    /// <param name="order">The tracked order, already at <see cref="StageMove.ToStage"/>.</param>
    /// <param name="move">The order number and the stage and status before and after.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    Task OnStageChangedAsync(Order order, StageMove move, CancellationToken cancellationToken);
}
