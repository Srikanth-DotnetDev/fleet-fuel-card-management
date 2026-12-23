using System.ComponentModel.DataAnnotations;
using FleetFuelCardManagement.Domain.Entities;

namespace FleetFuelCardManagement.Api.Contracts;

public sealed record IssueCardRequest(
    Guid VehicleId,
    [Required, StringLength(32, MinimumLength = 5)] string CardNumber,
    decimal DailyLimit,
    int TransactionCountLimit,
    [Required, MinLength(1)] FuelType[] FuelTypes);

public sealed record UpdatePolicyRequest(
    decimal DailyLimit,
    int TransactionCountLimit,
    [Required, MinLength(1)] FuelType[] FuelTypes);

public sealed record StatusChangeRequest([Required, StringLength(200)] string Reason);

public sealed record AuthorizeRequest(Guid TransactionId, decimal Amount, [Required] FuelType? FuelType);

public sealed record CardResponse(
    Guid Id,
    Guid VehicleId,
    string CardNumber,
    CardStatus Status,
    SpendPolicy SpendPolicy,
    IReadOnlyCollection<CardStatusEvent> StatusHistory)
{
    public static CardResponse From(FuelCard card) =>
        new(card.Id, card.VehicleId, card.MaskedCardNumber, card.Status, card.SpendPolicy, card.StatusHistory);
}
