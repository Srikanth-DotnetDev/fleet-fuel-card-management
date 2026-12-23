namespace FleetFuelCardManagement.Domain.Entities;

public enum CardStatus
{
    Active,
    Suspended
}

public enum FuelType
{
    Unleaded,
    Diesel,
    Hybrid,
    Electric
}

public sealed class FuelCard
{
    private readonly object _gate = new();
    private readonly List<CardStatusEvent> _statusHistory = new();
    private readonly Dictionary<Guid, CardAuthorization> _authorizations = new();

    private FuelCard(Guid vehicleId, string cardNumber, SpendPolicy spendPolicy, DateTimeOffset now)
    {
        VehicleId = vehicleId;
        CardNumber = cardNumber;
        SpendPolicy = spendPolicy;
        Status = CardStatus.Active;
        _statusHistory.Add(new CardStatusEvent(Status, now, "Issued"));
    }

    public Guid Id { get; } = Guid.NewGuid();
    public Guid VehicleId { get; }
    public string CardNumber { get; }
    public CardStatus Status { get; private set; }
    public SpendPolicy SpendPolicy { get; private set; }

    /// <summary>Card number with all but the last four characters hidden.</summary>
    public string MaskedCardNumber => CardNumber.Length <= 4
        ? new string('*', CardNumber.Length)
        : new string('*', CardNumber.Length - 4) + CardNumber[^4..];

    public IReadOnlyCollection<CardStatusEvent> StatusHistory
    {
        get { lock (_gate) { return _statusHistory.ToArray(); } }
    }

    public static FuelCard Issue(Guid vehicleId, string cardNumber, SpendPolicy spendPolicy, DateTimeOffset now)
    {
        if (vehicleId == Guid.Empty)
        {
            throw new ArgumentException("A vehicle is required.", nameof(vehicleId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(cardNumber);
        ArgumentNullException.ThrowIfNull(spendPolicy);
        return new FuelCard(vehicleId, cardNumber, spendPolicy, now);
    }

    public void UpdatePolicy(SpendPolicy newPolicy)
    {
        ArgumentNullException.ThrowIfNull(newPolicy);
        lock (_gate)
        {
            SpendPolicy = newPolicy;
        }
    }

    /// <returns>True if the status changed.</returns>
    public bool Suspend(string reason, DateTimeOffset now) => ChangeStatus(CardStatus.Active, CardStatus.Suspended, reason, now);

    /// <returns>True if the status changed.</returns>
    public bool Reactivate(string reason, DateTimeOffset now) => ChangeStatus(CardStatus.Suspended, CardStatus.Active, reason, now);

    /// <summary>
    /// Decides whether a purchase is allowed and records the decision. The check and the record
    /// happen under one lock, so concurrent purchases cannot jointly exceed a limit.
    /// </summary>
    public CardAuthorization Authorize(Guid transactionId, decimal amount, FuelType fuelType, DateTimeOffset now)
    {
        if (transactionId == Guid.Empty)
        {
            throw new ArgumentException("A transaction ID is required.", nameof(transactionId));
        }

        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Transaction amount must be positive.");
        }

        lock (_gate)
        {
            if (_authorizations.TryGetValue(transactionId, out var previous))
            {
                return previous.Amount == amount && previous.FuelType == fuelType
                    ? previous
                    : throw new CardConflictException("This transaction ID was already used for a different purchase.");
            }

            var decision = new CardAuthorization(transactionId, amount, fuelType, now, FindDeclineReason(amount, fuelType, now));
            _authorizations.Add(transactionId, decision);
            return decision;
        }
    }

    private DeclineReason? FindDeclineReason(decimal amount, FuelType fuelType, DateTimeOffset now)
    {
        if (Status != CardStatus.Active)
        {
            return DeclineReason.CardNotActive;
        }

        if (!SpendPolicy.AllowsFuelType(fuelType))
        {
            return DeclineReason.FuelTypeNotAllowed;
        }

        // The spending day runs midnight to midnight UTC.
        var approvedToday = _authorizations.Values
            .Where(a => a.Approved && a.Timestamp.UtcDateTime.Date == now.UtcDateTime.Date)
            .ToArray();

        if (approvedToday.Length >= SpendPolicy.TransactionCountLimit)
        {
            return DeclineReason.TransactionCountExceeded;
        }

        return approvedToday.Sum(a => a.Amount) + amount > SpendPolicy.DailyLimit
            ? DeclineReason.DailyLimitExceeded
            : null;
    }

    private bool ChangeStatus(CardStatus from, CardStatus to, string reason, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (Status == to)
            {
                return false;
            }

            if (Status != from)
            {
                throw new CardConflictException($"A card that is {Status} cannot become {to}.");
            }

            Status = to;
            _statusHistory.Add(new CardStatusEvent(to, now, reason));
            return true;
        }
    }
}

public sealed class SpendPolicy
{
    private SpendPolicy(decimal dailyLimit, int transactionCountLimit, IReadOnlyCollection<FuelType> allowedFuelTypes)
    {
        DailyLimit = dailyLimit;
        TransactionCountLimit = transactionCountLimit;
        AllowedFuelTypes = allowedFuelTypes.ToArray();
    }

    public decimal DailyLimit { get; }
    public int TransactionCountLimit { get; }
    public IReadOnlyCollection<FuelType> AllowedFuelTypes { get; }

    public static SpendPolicy Create(decimal dailyLimit, int transactionCountLimit, IEnumerable<FuelType> allowedFuelTypes)
    {
        if (dailyLimit <= 0 || transactionCountLimit <= 0 || allowedFuelTypes is null || !allowedFuelTypes.Any())
        {
            throw new ArgumentException("Policy limits must be positive and valid.");
        }

        return new SpendPolicy(dailyLimit, transactionCountLimit, allowedFuelTypes.Distinct().ToArray());
    }

    public bool AllowsFuelType(FuelType fuelType) => AllowedFuelTypes.Contains(fuelType);
}

public sealed record CardStatusEvent(CardStatus Status, DateTimeOffset Timestamp, string Reason);
