# Observability

## Uge 47: Fluentd og GraphQL på main

Kildegrundlag: [Compose](../docker-compose.yml),
[fluent.conf](../fluentd/fluent.conf) og
[Program.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Program.cs).
Nedenstående er kontrolleret mod `main` ved commit `41fd45d`, ikke ved en ny kørsel.

### Logtransport

`ChannelService` bruger `ILogger`. API-containerens stdout/stderr gemmes af Dockers
`json-file`-driver. Fluentd er en separat container, der tailer
`/fluentd/log/containers/*/*.log` fra et read-only mount af værtsmaskinens
`/var/lib/docker/containers`. JSON-linjerne parses, filtreres og sendes til
Fluentds egen stdout. Port 24224 er eksponeret, men konfigurationen har ingen
`forward`-input; API'et sender derfor ikke logs direkte til den port.

```mermaid
flowchart LR
  API[API: ILogger / stdout] --> D[Docker: json-file]
  D -->|read-only mount| F[Fluentd: tail og JSON-parse]
  F --> G[Filter: attrs.tag = channel-management-api]
  G --> OUT[Fluentd stdout]
```

**Begrænsning:** filteret kræver `attrs.tag=channel-management-api`, men Compose
konfigurerer kun driveren og ingen log-attribut, der giver dette tag. Der er derfor
ikke belæg for, at API-loggene passerer filteret med denne opsætning. Læsning af
Docker-mappen kræver desuden passende adgang på værten; position-filen ligger ikke
i et vedvarende volume. Levering, genlæsning og tab ved genstart er ikke afprøvet i
gemte resultater her. Central loglagring er ikke opsat og er valgfri i sidecar-labbet.

### GraphQL-præsentation

HotChocolate registreres med `AddGraphQLServer`, `AddQueryType<ChannelQuery>` og
`AddMutationType<ChannelMutation>`. Begge klasser genbruger `ChannelService`,
så databaseoperationerne ligger i samme servicelag som REST.

| Klasse | Eksisterende resolver | Servicemetode |
| --- | --- | --- |
| `ChannelQuery` | `GetChannelsAsync` | `GetChannelsAsync` |
| `ChannelQuery` | `GetChannelByIdAsync(channelId)` | `GetChannelByIdAsync` |
| `ChannelMutation` | `CreateChannel(input)` | `CreateChannelAsync` |
| `ChannelMutation` | `UpdateChannel(channelId, input)` | `UpdateChannelAsync` |
| `ChannelMutation` | `DeleteChannel(channelId)` | `DeleteChannelAsync` |

Se [ChannelQuery.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/GraphQL/ChannelQuery.cs)
og [ChannelMutation.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/GraphQL/ChannelMutation.cs).
Der **findes mutations i denne branch**, men `Program.cs` kalder ikke
`MapGraphQL()`. Et tilgængeligt `/graphql`-endpoint eller et kørt schema kan derfor
ikke dokumenteres. Resolverne efterspørger desuden en navngiven service
`[Service("channelService")]`, mens DI kun registrerer `AddScoped<ChannelService>()`.

REST-controllerens `[Authorize]`, modelvalidering og særskilte kontrol af tomt
`ServerId` følger ikke automatisk med til GraphQL. Der ses ingen tilsvarende
GraphQL-autorisation. Disse huller er beskrevet, ikke rettet.
GraphQL-HTTP-tests og gemte resultater på denne `main`: **Ikke dokumenteret**.

## Eksisterende OpenTelemetry-opsætning

The current API is in `apps/channel-management-microservice/src/ChannelManagement.Api`.
OpenTelemetry registration and packages are present, and `/metrics` is mapped for
Prometheus scraping. `/health` checks liveness only. See the repository README for
SQL Server/RabbitMQ configuration and the required migration setup.

## Start

Run from the repository root:

```sh
docker compose up --build -d
curl -f http://localhost:18080/health
```

The API runs at http://localhost:18080 and Jaeger at http://localhost:16687.
Host ports are configurable without changing internal container addresses:

```sh
BIZCORD_API_PORT=18081 BIZCORD_JAEGER_PORT=16688 BIZCORD_PROMETHEUS_PORT=19091 docker compose up --build -d
```

Use the corresponding host ports in subsequent curl commands. Stop with
`docker compose down`, using the same overrides if applicable.

## OpenTelemetry (#6)

The service `Bizcord.ChannelManagementService` instruments ASP.NET Core
requests and outgoing HttpClient calls. HTTP request and .NET runtime metrics
are exposed at `/metrics`. `OpenTelemetry__ServiceName` can override the name.
Traces are exported over OTLP/gRPC to `http://jaeger:4317` on the Compose network.
Jaeger stores traces in memory; recreating the container clears them.

```sh
for request in 1 2 3; do curl -fsS http://localhost:18080/health; done
curl -fsS http://localhost:18080/metrics
curl -fsSG http://localhost:16687/api/traces \
  --data-urlencode 'service=Bizcord.ChannelManagementService' \
  --data-urlencode 'operation=GET /health' \
  --data-urlencode 'lookback=1h'
```

Allow a few seconds for the trace batch exporter. In Jaeger select the service
and search for `GET /health`.

SQL/EF registration and Swagger are preserved. `/health` only checks application
liveness, not SQL connectivity. The Compose stack includes SQL Server and
RabbitMQ. The API's container connection strings target those services. Apply
migrations as documented in the README before database-dependent requests. The API container runs in Production, so Swagger is not exposed.
HttpClient instrumentation is configured, but this scaffold has no outgoing calls
to demonstrate. The Prometheus ASP.NET Core exporter is pinned to a beta release.

## Prometheus (#13)

Open http://localhost:19090/targets and confirm `channel-management-api` is `UP`.
`BIZCORD_PROMETHEUS_PORT` overrides the host port. Prometheus scrapes
`http://channel-management-api:8080/metrics` every five seconds; host port
overrides do not change this address. No credentials are required by this local
observability configuration. Ports are bound to loopback only.

```sh
curl -fsS http://localhost:19090/api/v1/targets
curl -fsSG http://localhost:19090/api/v1/query \
  --data-urlencode 'query=up{job="channel-management-api"}'
curl -fsSG http://localhost:19090/api/v1/query \
  --data-urlencode 'query=http_server_request_duration_seconds_count{job="channel-management-api",http_route="/health"}'
```

The `up` query should return `1`. Record the request count, send three more
`curl -fsS http://localhost:18080/health` requests, then repeat the count query
after the next scrape. It should increase by three. The counter resets when
the API restarts. Metrics for `/metrics` itself are also recorded, so use the
`/health` route filter. This local stack does not configure durable storage for
Prometheus or Jaeger.

## Checks

```sh
dotnet build apps/channel-management-microservice/src/ChannelManagement.Api/ChannelManagement.Api.csproj
docker compose config --quiet
docker compose exec -T prometheus promtool check config /etc/prometheus/prometheus.yml
```

The HTTP integration test project contains 14 CRUD test cases; see the
[README test instructions](../README.md#run-crud-tests). These require the running
API and migrated SQL database. Outgoing HttpClient traces are not covered by
this demonstration. Existing nullable-model warnings are outside these
observability issues.