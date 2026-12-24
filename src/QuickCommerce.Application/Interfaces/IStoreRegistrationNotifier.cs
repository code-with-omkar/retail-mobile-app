using QuickCommerce.Domain;

namespace QuickCommerce.Application.Interfaces;

/// <summary>Tells the store owner about a review decision (approved, needs more information, rejected) by SMS and email.</summary>
public interface IStoreRegistrationNotifier
{
    /// <summary>
    /// Best effort and never throws: a failed or unavailable channel is logged and skipped, because the decision is already saved
    /// and must not be undone by a delivery problem. Does nothing for statuses that are not a decision.
    /// </summary>
    Task NotifyDecisionAsync(StoreRegistration registration, CancellationToken cancellationToken = default);
}
