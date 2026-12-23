using FleetFuelCardManagement.Application.Abstractions;
using FleetFuelCardManagement.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace FleetFuelCardManagement.Infrastructure.Services;

/// <summary>Writes card events to the log. A message broker can replace it behind the same interface.</summary>
public sealed class LoggingCardEventPublisher(ILogger<LoggingCardEventPublisher> logger) : ICardEventPublisher
{
    public void PublishCardIssued(FuelCard card) => Log("CardIssued", card);
    public void PublishCardSuspended(FuelCard card) => Log("CardSuspended", card);
    public void PublishCardReactivated(FuelCard card) => Log("CardReactivated", card);
    public void PublishPolicyChanged(FuelCard card) => Log("PolicyChanged", card);

    // Card IDs only: card numbers must never reach the logs.
    private void Log(string eventName, FuelCard card) =>
        logger.LogInformation("{EventName} for card {CardId}", eventName, card.Id);
}
