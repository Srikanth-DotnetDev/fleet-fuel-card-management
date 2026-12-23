using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FleetFuelCardManagement.Api.Tests;

public class FuelCardApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Cards = "/api/v1/fuel-cards";
    private readonly HttpClient _client;

    public FuelCardApiTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    private static object NewCard(Guid? vehicleId = null, string fuelType = "Diesel") => new
    {
        vehicleId = vehicleId ?? Guid.NewGuid(),
        cardNumber = "CARD-2001",
        dailyLimit = 100m,
        transactionCountLimit = 5,
        fuelTypes = new[] { fuelType }
    };

    private async Task<string> IssueCardAsync()
    {
        var response = await _client.PostAsJsonAsync(Cards, NewCard());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
    }

    [Fact]
    public async Task GetHealth_ReturnsOk()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health")).StatusCode);
    }

    [Fact]
    public async Task IssuedCard_CanBeReadBack_WithMaskedNumber()
    {
        var id = await IssueCardAsync();

        var card = await _client.GetFromJsonAsync<JsonElement>($"{Cards}/{id}");

        Assert.Equal("*****2001", card.GetProperty("cardNumber").GetString());
        Assert.Equal("Active", card.GetProperty("status").GetString());
    }

    [Fact]
    public async Task SecondActiveCardForVehicle_ReturnsConflict()
    {
        var vehicleId = Guid.NewGuid();
        await _client.PostAsJsonAsync(Cards, NewCard(vehicleId));

        var response = await _client.PostAsJsonAsync(Cards, NewCard(vehicleId));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task UnknownFuelType_ReturnsBadRequest()
    {
        var response = await _client.PostAsJsonAsync(Cards, NewCard(fuelType: "Water"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UnknownCard_ReturnsNotFound()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{Cards}/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Authorization_OverDailyLimit_IsDeclinedWithReason()
    {
        var id = await IssueCardAsync();

        var response = await _client.PostAsJsonAsync($"{Cards}/{id}/authorizations",
            new { transactionId = Guid.NewGuid(), amount = 150m, fuelType = "Diesel" });
        var decision = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(decision.GetProperty("approved").GetBoolean());
        Assert.Equal("DailyLimitExceeded", decision.GetProperty("declineReason").GetString());
    }
}
