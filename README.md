# Fleet Fuel Card Management

A .NET 8 API that issues fuel cards to company vehicles and decides, purchase by purchase, whether each card may be used.

![CI](https://github.com/Srikanth-DotnetDev/fleet-fuel-card-management/actions/workflows/ci.yml/badge.svg)

## What it does

- Issues, suspends and reactivates cards, with one active card per vehicle
- Approves or declines purchases against a daily limit, a transaction count and allowed fuel types
- Returns the reason for every decline
- Keeps the status history of each card
- Raises an event when a card or its policy changes

## Design decisions

| Problem | Approach |
|---|---|
| A client retries after a timeout | The caller supplies a transaction ID. A repeat returns the first decision and is not counted twice. |
| Two purchases arrive at once | The limit check and the record happen under one lock, so together they cannot exceed the limit. |
| A lost card is found after its replacement is issued | Reactivation is refused while the vehicle has another active card. |
| Card numbers are sensitive | Responses show the last four characters only, and logs contain card IDs only. |
| Declines are routine | A decline is a normal result with a reason, not an exception. |

## Structure

```mermaid
flowchart LR
    Api --> Application --> Domain
    Infrastructure --> Application
    Api -. registers .-> Infrastructure
```

`Domain` holds the rules and depends on nothing. `Application` defines the interfaces that `Infrastructure` implements, so storage and messaging can change without touching the rules.

## Run it

You need the .NET 8 SDK.

```bash
dotnet run --project src/FleetFuelCardManagement.Api --launch-profile http
```

Swagger opens at `http://localhost:5003/swagger`. Sample requests are in [`FleetFuelCardManagement.Api.http`](src/FleetFuelCardManagement.Api/FleetFuelCardManagement.Api.http).

```bash
dotnet test
```

## Endpoints

| Method | Path | Purpose |
|---|---|---|
| POST | `/api/v1/fuel-cards` | Issue a card |
| GET | `/api/v1/fuel-cards/{id}` | Read a card |
| PUT | `/api/v1/fuel-cards/{id}/policy` | Change its limits |
| POST | `/api/v1/fuel-cards/{id}/suspend` | Suspend it |
| POST | `/api/v1/fuel-cards/{id}/reactivate` | Reactivate it |
| POST | `/api/v1/fuel-cards/{id}/authorizations` | Approve or decline a purchase |
| GET | `/health` | Health check |

Errors use the standard problem-details format: 400 for invalid input, 404 for an unknown card and 409 for a conflict.

## Current limits

- Cards are held in memory and events go to the log. The next steps are a database, with a unique index for active cards, and a message broker.
- The API has no authentication.
- The spending day runs midnight to midnight UTC.
