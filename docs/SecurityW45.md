# ChannelManagement – East/West security

## Uge 43 og 45: Aktuel afgrænsning

Kontrolleret mod `main`, commit `41fd45d`. Dette repo indeholder microservicen,
ikke gatewayens rutefil eller tokenudsteder. Ocelot-pakken alene er ikke en
gateway: `Program.cs` registrerer hverken Ocelot eller gateway-middleware.
De tidligere gateway-forsøg nedenfor bevares som historiske noter, ikke som
verifikation af en gateway i denne branch.

### Ruter og kommunikation (uge 43)

| Faktisk servicerute | Metode | Krav og formål |
| --- | --- | --- |
| `/api/channels` | GET, POST | Gyldigt bearer-token; hent liste eller opret kanal. |
| `/api/channels/{id:guid}` | GET, PUT, DELETE | Gyldigt bearer-token; hent, opdatér eller slet en kanal. |
| `/health` | GET | Anonym liveness, uden afhængighedskontrol. |
| `/metrics` | GET | Anonyme Prometheus-metrics. |

REST går gennem `ChannelManagementController` til `ChannelService` og EF Core.
Compose eksponerer API'et på loopback-port 18080 til containerport 8080.
Interne kanalforespørgsler går via RabbitMQ til `ChannelQueryResponder`, ikke via
en intern HTTP-rute. Se [Messaging](Messaging.md).

Den historiske gateway brugte `/channels`, tokenkrav og `role: member`.
Den præcise omskrivning, stivariabler, downstream-adresse og middleware til
`X-UserId` kan **ikke efterprøves i dette repo**. Tabellen ovenfor er derfor
microservicens faktiske ruter, ikke en opfundet gatewaykonfiguration.

## Starting point

| Gap | Risk |
|---|---|
| The service had no authentication of its own | Anyone who could reach the service port (18080 / 5041) bypassed the gateway entirely and got full CRUD access without a token. |
| `X-UserId` trusted from the request | The gateway strips and re-adds this header from the validated token, but a direct call could set it to any value. |
| RabbitMQ used the default account | Anything able to reach the broker could read our queues or send requests pretending to be another service. |
| `/test-channels` debug endpoint | Unauthenticated request/reply access through the broker. |

The principle behind the changes: **being inside the network is not proof of anything** (zero trust). Each component checks for itself instead of relying on the component in front of it.

---

## 1. Authentication mechanism – JWT

**Choice:** JWT bearer tokens, the same tokens the API gateway already validates.

- Servicen validerer signatur med en symmetrisk `AuthenticationProviderKey` og
  kontrollerer levetid med `ClockSkew = 0`. Issuer og audience kontrolleres ikke.
- `MapInboundClaims = false` bevarer `sub` og `role`; de vælges som navn og rolle.
- Gatewayens `/faucet`, HMAC-SHA256 og tokenlevetid på en time er beskrevet i de
  oprindelige noter, men tokenudstederen findes ikke i denne branch. Identiske
  indstillinger mellem gateway og service er derfor ikke efterprøvet her.
- Servicen udsteder ikke tokens. Valget genbruger JWT-identitet frem for en
  separat statisk API-nøgle; det beviser ikke, at en bruger er medlem af et workspace.

Kilde: [Program.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Program.cs).

## 2. Authorization mechanism

| Layer | Checks | Implementation |
|---|---|---|
| API gateway (historiske noter) | Valid token **and** `role: member` | `AuthenticationOptions` + `RouteClaimsRequirement` på `/channels`; konfigurationen er ikke med her. |
| ChannelManagement | Valid token, any role | `[Authorize]` on `ChannelManagementController` |

**Decision: the service requires a valid token but does not repeat the role check.** The service's job is to reject unauthenticated and forged requests; role rules live in one place (the gateway). Consequence, accepted deliberately: a `guest` token is rejected by the gateway (403) but accepted on a direct call to the service (200). Repeating the role check in the service (`[Authorize(Roles = "member")]`) would close this, at the cost of keeping role rules in sync in two places.

## 3. Internal endpoints

**Decision: no separate `/internal/...` HTTP endpoints.**
ChannelManagement's service-to-service communication goes through RabbitMQ (`ChannelQueryResponder` answers `ChannelsAndCategoriesRequest` via request/reply), not HTTP. Adding internal HTTP routes that nothing calls would add attack surface without a use. If another service needs HTTP access later, the planned approach is a gateway route with `RouteClaimsRequirement: { "role": "internal-service" }` plus `[Authorize(Roles = "internal-service")]` on the endpoint.

East/west security for our actual internal traffic therefore means **securing the broker** (section 4).

The temporary `/test-channels` endpoint was removed.

## 4. RabbitMQ credentials

- Compose læser `RABBITMQ_USER` og `RABBITMQ_PASSWORD` og giver dem til både
  brokerens oprettelse af standardbruger og API'ets forbindelsesstreng.
- Den tidligere lokale bruger hed `channelmanagement`; navnet er ikke fastlagt
  i Compose. User-secrets kan overstyre `ConnectionStrings:RabbitMq` lokalt,
  men deres indhold er ikke undersøgt eller gengivet her.
- Der findes ingen deklarativ broker-policy med mindst mulige rettigheder i
  repoet. Broker-login autentificerer forbindelsen, ikke hver beskeds afsender
  eller ret til et bestemt workspace. Ingen TLS eller mTLS er konfigureret her.
- Oprettelse af standardbruger gælder en ny broker-datamappe; miljøvariabler alene
  ændrer ikke automatisk eksisterende brugere.

## 5. Where the secrets live

| Secret | Docker | Local `dotnet run` | Committed? |
|---|---|---|---|
| `AuthenticationProviderKey` | `.env` → `AUTHENTICATION_PROVIDER_KEY` | user-secrets | No |
| RabbitMQ user/password | `.env` | user-secrets | No |
| SQL Server `sa` password | `docker-compose.yml` / `appsettings.json` | `appsettings.json` | **Yes – to be moved to Vault** |

The service fails at startup with a clear message if `AuthenticationProviderKey` is missing, rather than rejecting every request with 401 later.

Setup for a new team member: copy `.env.example` to `.env` and fill in values, and run `dotnet user-secrets set` for the two keys above in `ChannelManagement.Api`.

---

## 6. HashiCorp Vault (uge 45)

**Ikke implementeret i denne branch.** Der er ingen Vault-service i Compose,
Vault-klient, secret-hentning i `Program.cs`, auth-metode, tokenfornyelse eller
policy-fil. `.env` og user-secrets er konfigurationskilder, ikke Vault.
Der kan derfor ikke dokumenteres et login-flow, en secret-sti eller en afgrænset
læse-policy. Vault er fortsat fremtidigt arbejde. Ingen secret-værdier er medtaget.

## Testing

Følgende tabeller er bevarede **historiske manuelle observationer** fra den
tidligere opsætning. Der er ikke angivet rå logs eller en commitbinding.
De er ikke genkørt her og beviser ikke gateway- eller brokeropsætningen på `main`.

Tokens from the gateway faucet; requests sent **directly to the service** (`http://localhost:5041`), bypassing the gateway.

| Request | Expected | Result |
|---|---|---|
| No token | 401 | **401** `WWW-Authenticate: Bearer` |
| Invalid token (`Bearer garbage`) | 401 | **401** `error="invalid_token"` |
| Valid token, `role: member` | 200 | **200** |
| Valid token, `role: guest` | 200 (service checks validity, not role) | **200** |

Before the change, the same direct call without a token returned 200. The `member` result also proves the shared key is configured correctly: the service accepts a token signed by the gateway.

Gateway tests (from the previous week, through `http://localhost:8080`): no token 401, invalid token 401, member 200, guest 403.

RabbitMQ:

| Test | Result |
|---|---|
| Management UI login with default account | Rejected – user no longer exists |
| `rabbitmqctl list_users` | Only `channelmanagement` |
| API started without credentials (falls back to `host=localhost` → `guest`) | Connection refused by broker |
| API started with the new credentials | "ChannelQueryResponder registered" |

---

## Known limitations / future work

- **One shared key for everything.** User tokens and service tokens are signed the same way; only the `role` claim separates them. Anyone holding the key can mint any token. Asymmetric signing (the gateway signs with a private key, services validate with the public key) would mean services cannot issue tokens.
- **No issuer or audience in the tokens.** A token issued for one purpose is accepted anywhere. Adding `aud` (e.g. `internal-api`) would stop a user token from being reused against internal routes.
- **The faucet issues tokens with any claims**, including `role: internal-service`. Acceptable for the exercise; a real system needs an identity provider that decides which claims a caller gets.
- **`/metrics` is unauthenticated.** It exposes traffic and error data. Planned: serve it on a separate port that is not published by compose, reachable only by Prometheus inside the Docker network.
- **Historisk brokerbruger havde administratorrettigheder.** Aktuelle tags og
  vhost-rettigheder kan ikke fastslås ud fra miljøvariablerne. En mindst-mulig-
  rettigheds-policy er ikke dokumenteret i repoet.
- **No TLS** between gateway, service and broker (local development setup).
- **Secrets i konfiguration.** SQL-forbindelsen indeholder en adgangskode i
  Compose. Gatewayens konfiguration er ikke med her og kan ikke kontrolleres.
  Flytning til Vault er ikke udført i denne branch.

CRUD-testene i [UnitTestCRUD.cs](../tests/ChannelManagement.Api.IntegrationTests/UnitTestCRUD.cs)
sender ikke bearer-token, mens controlleren kræver `[Authorize]`. De tidligere
forventninger om succes er derfor ikke bevis for grønne tests på den aktuelle
beskyttede API. Ingen tests er kørt under denne dokumentationsopdatering.
