using FleetFuelCardManagement.Application.Abstractions;
using FleetFuelCardManagement.Domain.Entities;

namespace FleetFuelCardManagement.Application.Services;

public sealed class FuelCardApplicationService(
    IFuelCardRepository repository,
    ICardEventPublisher publisher,
    TimeProvider clock)
{
    // Serialises the "one active card per vehicle" check with the write that depends on it.
    // This works for one process. With a database, use a filtered unique index instead.
    private readonly object _activeCardGate = new();

    public FuelCard IssueCard(Guid vehicleId, string cardNumber, SpendPolicy policy)
    {
        var card = FuelCard.Issue(vehicleId, cardNumber, policy, clock.GetUtcNow());
        lock (_activeCardGate)
        {
            EnsureNoActiveCard(vehicleId);
            repository.Add(card);
        }

        publisher.PublishCardIssued(card);
        return card;
    }

    public FuelCard GetCard(Guid cardId) => repository.GetById(cardId) ?? throw new CardNotFoundException(cardId);

    public FuelCard UpdatePolicy(Guid cardId, SpendPolicy policy)
    {
        var card = GetCard(cardId);
        card.UpdatePolicy(policy);
        publisher.PublishPolicyChanged(card);
        return card;
    }

    public FuelCard SuspendCard(Guid cardId, string reason)
    {
        var card = GetCard(cardId);
        if (card.Suspend(reason, clock.GetUtcNow()))
        {
            publisher.PublishCardSuspended(card);
        }

        return card;
    }

    public FuelCard ReactivateCard(Guid cardId, string reason)
    {
        var card = GetCard(cardId);
        bool changed;
        lock (_activeCardGate)
        {
            if (card.Status != CardStatus.Active)
            {
                EnsureNoActiveCard(card.VehicleId);
            }

            changed = card.Reactivate(reason, clock.GetUtcNow());
        }

        if (changed)
        {
            publisher.PublishCardReactivated(card);
        }

        return card;
    }

    public CardAuthorization Authorize(Guid cardId, Guid transactionId, decimal amount, FuelType fuelType) =>
        GetCard(cardId).Authorize(transactionId, amount, fuelType, clock.GetUtcNow());

    private void EnsureNoActiveCard(Guid vehicleId)
    {
        if (repository.GetActiveByVehicle(vehicleId) is not null)
        {
            throw new CardConflictException("A vehicle can only have one active card.");
        }
    }
}
