# ChannelManagement – Routing & authorization (week 43)

Tasks: **01 Add a routing configuration for your microservice** and **02 Implement authorization**.

Scope: how client requests reach ChannelManagement through the API gateway, and who is allowed through. The protection inside the service itself was added later and is described in [week 45](SecurityW45.md).

## Where the parts live

| Part | Location |
| --- | --- |
| Ocelot gateway, its route file and the token faucet | **Not in this repository** (separate gateway project) |
| Routes exposed by the service | [ChannelManagementController.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Controllers/ChannelManagementController.cs) |
| Token validation in the service | [Program.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Program.cs) |

The service project references the `Ocelot` package but does not use it: there is no `AddOcelot()` or `UseOcelot()` in `Program.cs`.

---

## Task 01 – Routing

Clients call the gateway, and the gateway forwards to the service. Clients therefore need only one address and do not need to know where each microservice runs.

```mermaid
flowchart LR
    C[Client] -->|"/channels"| G[Ocelot gateway :8080]
    G -->|"/api/channels"| S[ChannelManagement.Api]
    S --> D[(SQL Server)]
```

The gateway has two channel routes: one for the collection and one for a single channel. They lead to these service routes:

| Service route | Methods | Purpose |
| --- | --- | --- |
| `/api/channels` | GET, POST | List channels, create a channel |
| `/api/channels/{id:guid}` | GET, PUT, DELETE | Read, update or delete one channel |

`/health` and `/metrics` are operational endpoints on the service and need no token.

Inside Docker Compose the service listens on `channel-management-api:8080`. From the host it is published on `127.0.0.1:18080`.

> **TODO (group):** insert the two channel routes from the gateway's Ocelot configuration here. They cannot be copied from this repository.

## Task 02 – Authorization

Authorization at the gateway has two steps:

1. **Authentication** – `AuthenticationOptions` on the routes requires a valid JWT. Otherwise the gateway answers 401.
2. **Authorization** – `RouteClaimsRequirement` requires the claim `role: member`. A valid token with another role gets 403.

For the exercise, tokens come from the gateway's `POST /faucet` endpoint. The gateway also removes any `X-UserId` header sent by the client and sets it again from the validated token, so a client cannot pretend to be another user.

**Why at the gateway?** The role rule lives in one place, and rejected requests never reach the service. The weakness is that a call directly to the service port bypasses the gateway. That gap was closed in [week 45](SecurityW45.md), where the service started validating tokens itself.

## Testing

Through the gateway (`http://localhost:8080`), as recorded by the group in the [week 45 document](SecurityW45.md#testing):

| Request | Result |
| --- | --- |
| No token | 401 |
| Invalid token | 401 |
| Valid token, `role: member` | 200 |
| Valid token, `role: guest` | 403 |

## Known limitations

- The gateway is not part of this repository or its Compose file, so the full route cannot be started or tested from here.
- The role check exists only in the gateway. On a direct call, the service accepts any valid token.
- Having the `member` role does not prove membership of a specific server. The service does not store which users belong to which channels.
