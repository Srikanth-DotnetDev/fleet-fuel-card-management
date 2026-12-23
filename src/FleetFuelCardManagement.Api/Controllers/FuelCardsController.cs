using FleetFuelCardManagement.Api.Contracts;
using FleetFuelCardManagement.Application.Services;
using FleetFuelCardManagement.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace FleetFuelCardManagement.Api.Controllers;

[ApiController]
[Route("api/v1/fuel-cards")]
public sealed class FuelCardsController(FuelCardApplicationService service) : ControllerBase
{
    [HttpPost]
    public ActionResult<CardResponse> IssueCard(IssueCardRequest request)
    {
        var policy = SpendPolicy.Create(request.DailyLimit, request.TransactionCountLimit, request.FuelTypes);
        var card = service.IssueCard(request.VehicleId, request.CardNumber, policy);
        return CreatedAtAction(nameof(GetCard), new { cardId = card.Id }, CardResponse.From(card));
    }

    [HttpGet("{cardId:guid}")]
    public CardResponse GetCard(Guid cardId) => CardResponse.From(service.GetCard(cardId));

    [HttpPut("{cardId:guid}/policy")]
    public CardResponse UpdatePolicy(Guid cardId, UpdatePolicyRequest request)
    {
        var policy = SpendPolicy.Create(request.DailyLimit, request.TransactionCountLimit, request.FuelTypes);
        return CardResponse.From(service.UpdatePolicy(cardId, policy));
    }

    [HttpPost("{cardId:guid}/suspend")]
    public CardResponse Suspend(Guid cardId, StatusChangeRequest request) =>
        CardResponse.From(service.SuspendCard(cardId, request.Reason));

    [HttpPost("{cardId:guid}/reactivate")]
    public CardResponse Reactivate(Guid cardId, StatusChangeRequest request) =>
        CardResponse.From(service.ReactivateCard(cardId, request.Reason));

    /// <summary>Approves or declines a purchase. A decline is a normal result, so it also returns 200.</summary>
    [HttpPost("{cardId:guid}/authorizations")]
    public CardAuthorization Authorize(Guid cardId, AuthorizeRequest request) =>
        service.Authorize(cardId, request.TransactionId, request.Amount, request.FuelType!.Value);
}
