using Rawaq.Domain.Sales;

namespace Rawaq.Application.Abstractions.Sales;

/// <summary>
/// A part that reacts when an order is created (part 27; the same idea as <see cref="IOrderStageObserver"/>). The create endpoint and the quote conversion call every registered observer
/// (<c>services.AddScoped&lt;IOrderCreatedObserver, X&gt;()</c>) right after the new order was added to the context, <b>inside the caller's transaction and before it saves</b>: an observer adds its own entities
/// and never calls <c>SaveChanges</c>. The customer of the order may itself be new in the same transaction (a quote converted for a new customer), so read it from the context's local view first.
/// An exception rolls the creation back, so an observer throws only for a programming error.
/// </summary>
public interface IOrderCreatedObserver
{
    /// <param name="order">The new, tracked order (its number and id are set).</param>
    /// <param name="cancellationToken">Cancellation.</param>
    Task OnOrderCreatedAsync(Order order, CancellationToken cancellationToken);
}
