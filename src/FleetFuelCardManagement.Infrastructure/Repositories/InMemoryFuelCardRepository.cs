using System.Collections.Concurrent;
using FleetFuelCardManagement.Application.Abstractions;
using FleetFuelCardManagement.Domain.Entities;

namespace FleetFuelCardManagement.Infrastructure.Repositories;

/// <summary>Holds cards for the life of the process, so it must be registered as a singleton.</summary>
public sealed class InMemoryFuelCardRepository : IFuelCardRepository
{
    private readonly ConcurrentDictionary<Guid, FuelCard> _cards = new();

    public void Add(FuelCard card) => _cards[card.Id] = card;

    public FuelCard? GetById(Guid cardId) => _cards.GetValueOrDefault(cardId);

    public FuelCard? GetActiveByVehicle(Guid vehicleId) =>
        _cards.Values.FirstOrDefault(card => card.VehicleId == vehicleId && card.Status == CardStatus.Active);
}
