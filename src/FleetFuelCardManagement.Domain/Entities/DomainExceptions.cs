namespace FleetFuelCardManagement.Domain.Entities;

public sealed class CardNotFoundException(Guid cardId) : Exception($"Card {cardId} was not found.");

/// <summary>The request is valid but conflicts with the current state.</summary>
public sealed class CardConflictException(string message) : Exception(message);
