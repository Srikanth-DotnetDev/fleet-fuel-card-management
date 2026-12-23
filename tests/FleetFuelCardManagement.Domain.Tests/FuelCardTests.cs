using FleetFuelCardManagement.Application.Abstractions;
using FleetFuelCardManagement.Application.Services;
using FleetFuelCardManagement.Domain.Entities;
using FleetFuelCardManagement.Infrastructure.Repositories;

namespace FleetFuelCardManagement.Domain.Tests;

public class FuelCardTests
{
    private static readonly DateTimeOffset Noon = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private static FuelCard NewCard(decimal dailyLimit = 100m, int countLimit = 5) =>
        FuelCard.Issue(Guid.NewGuid(), "CARD-1001", SpendPolicy.Create(dailyLimit, countLimit, new[] { FuelType.Diesel }), Noon);

    private static CardAuthorization Buy(FuelCard card, decimal amount, DateTimeOffset? at = null) =>
        card.Authorize(Guid.NewGuid(), amount, FuelType.Diesel, at ?? Noon);

    [Fact]
    public void Authorize_AddsUpSpendAcrossTheDay()
    {
        var card = NewCard(dailyLimit: 100m);

        Assert.True(Buy(card, 60m).Approved);
        Assert.Equal(DeclineReason.DailyLimitExceeded, Buy(card, 60m).DeclineReason);
        Assert.True(Buy(card, 40m).Approved);
    }

    [Fact]
    public void Authorize_EnforcesTransactionCount()
    {
        var card = NewCard(countLimit: 1);

        Assert.True(Buy(card, 10m).Approved);
        Assert.Equal(DeclineReason.TransactionCountExceeded, Buy(card, 10m).DeclineReason);
    }

    [Fact]
    public void Authorize_ResetsLimitsOnTheNextUtcDay()
    {
        var card = NewCard(dailyLimit: 100m);
        Buy(card, 100m);

        Assert.True(Buy(card, 100m, Noon.AddDays(1)).Approved);
    }

    [Fact]
    public void Authorize_DeclinesFuelTypeOutsidePolicy()
    {
        var decision = NewCard().Authorize(Guid.NewGuid(), 10m, FuelType.Unleaded, Noon);

        Assert.Equal(DeclineReason.FuelTypeNotAllowed, decision.DeclineReason);
    }

    [Fact]
    public void Authorize_DeclinesSuspendedCard()
    {
        var card = NewCard();
        card.Suspend("Fraud review", Noon);

        Assert.Equal(DeclineReason.CardNotActive, Buy(card, 10m).DeclineReason);
    }

    [Fact]
    public void Authorize_RetryWithSameTransactionIdIsCountedOnce()
    {
        var card = NewCard(dailyLimit: 100m);
        var id = Guid.NewGuid();

        var first = card.Authorize(id, 60m, FuelType.Diesel, Noon);
        var retry = card.Authorize(id, 60m, FuelType.Diesel, Noon.AddSeconds(5));

        Assert.Equal(first, retry);
        Assert.True(Buy(card, 40m).Approved);
    }

    [Fact]
    public void Authorize_ReusedTransactionIdWithDifferentAmountThrows()
    {
        var card = NewCard();
        var id = Guid.NewGuid();
        card.Authorize(id, 10m, FuelType.Diesel, Noon);

        Assert.Throws<CardConflictException>(() => card.Authorize(id, 20m, FuelType.Diesel, Noon));
    }

    [Fact]
    public void Authorize_ConcurrentPurchasesNeverExceedTheLimit()
    {
        var card = NewCard(dailyLimit: 100m, countLimit: 1000);
        var approved = 0;

        Parallel.For(0, 200, _ =>
        {
            if (Buy(card, 10m).Approved)
            {
                Interlocked.Increment(ref approved);
            }
        });

        Assert.Equal(10, approved);
    }

    [Fact]
    public void MaskedCardNumber_ShowsOnlyLastFour()
    {
        Assert.Equal("*****1001", NewCard().MaskedCardNumber);
    }

    [Fact]
    public void SpendPolicy_RejectsNonPositiveLimit()
    {
        Assert.Throws<ArgumentException>(() => SpendPolicy.Create(0m, 5, new[] { FuelType.Diesel }));
    }

    [Fact]
    public void IssueCard_WithExistingActiveCardForVehicle_Throws()
    {
        var (service, _) = NewService();
        var vehicleId = Guid.NewGuid();
        service.IssueCard(vehicleId, "CARD-1001", Policy);

        Assert.Throws<CardConflictException>(() => service.IssueCard(vehicleId, "CARD-1002", Policy));
    }

    [Fact]
    public void ReactivateCard_WhenVehicleHasAReplacementCard_Throws()
    {
        var (service, _) = NewService();
        var vehicleId = Guid.NewGuid();
        var lost = service.IssueCard(vehicleId, "CARD-1001", Policy);
        service.SuspendCard(lost.Id, "Lost");
        service.IssueCard(vehicleId, "CARD-1002", Policy);

        Assert.Throws<CardConflictException>(() => service.ReactivateCard(lost.Id, "Found"));
        Assert.Equal(CardStatus.Suspended, lost.Status);
    }

    [Fact]
    public void SuspendCard_Twice_PublishesOneEvent()
    {
        var (service, events) = NewService();
        var card = service.IssueCard(Guid.NewGuid(), "CARD-1001", Policy);

        service.SuspendCard(card.Id, "Lost");
        service.SuspendCard(card.Id, "Lost");

        Assert.Equal(new[] { "issued", "suspended" }, events.Names);
    }

    private static SpendPolicy Policy => SpendPolicy.Create(100m, 5, new[] { FuelType.Diesel });

    private static (FuelCardApplicationService Service, RecordingPublisher Events) NewService()
    {
        var events = new RecordingPublisher();
        return (new FuelCardApplicationService(new InMemoryFuelCardRepository(), events, TimeProvider.System), events);
    }

    private sealed class RecordingPublisher : ICardEventPublisher
    {
        public List<string> Names { get; } = new();
        public void PublishCardIssued(FuelCard card) => Names.Add("issued");
        public void PublishCardSuspended(FuelCard card) => Names.Add("suspended");
        public void PublishCardReactivated(FuelCard card) => Names.Add("reactivated");
        public void PublishPolicyChanged(FuelCard card) => Names.Add("policy");
    }
}
