namespace FleetFuelCardManagement.Domain.Entities;

public enum DeclineReason
{
    CardNotActive,
    FuelTypeNotAllowed,
    DailyLimitExceeded,
    TransactionCountExceeded
}

/// <summary>
/// The recorded decision for one purchase attempt. <see cref="TransactionId"/> is chosen by the
/// caller, so a retried request can be recognised and is never counted twice.
/// </summary>
public sealed record CardAuthorization(
    Guid TransactionId,
    decimal Amount,
    FuelType FuelType,
    DateTimeOffset Timestamp,
    DeclineReason? DeclineReason)
{
    public bool Approved => DeclineReason is null;
}
