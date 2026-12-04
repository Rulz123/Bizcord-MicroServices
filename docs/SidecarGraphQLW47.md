# ChannelManagement – Logging sidecar & GraphQL (week 47)

Tasks: **01 Implement a Sidecar for Logging** and **02 Add a GraphQL Presentation Layer**.

**Status:** both parts are in the code, but each needs a small configuration change on `main` before it works. See [Missing on main](#missing-on-main).

---

## Task 01 – Logging sidecar

The service only writes logs to stdout. A separate Fluentd container collects them and forwards them to a "central system", which the assignment simulates with Fluentd's own console.

```mermaid
flowchart LR
    A[ChannelManagement.Api] -->|stdout| B[Docker json-file log]
    B -->|read-only mount| C[Fluentd: tail + filter]
    C --> D[Fluentd stdout = central system]
```

| Part | File |
| --- | --- |
| Log statements with `ILogger` | [ChannelService.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Services/ChannelService.cs) |
| Log driver and the `fluentd` container | [docker-compose.yml](../docker-compose.yml) |
| Input, filter and output | [fluent.conf](../fluentd/fluent.conf) |

`fluent.conf` has three parts:

1. **`<source>`** reads Docker's log files and parses each line as JSON. `time_type` and `time_format` are needed for Docker's timestamps. Without them, Fluentd showed the year 1970.
2. **`<filter>`** keeps only logs tagged `channel-management-api`. Without it, Fluentd would also read its own output and print it again in an endless loop.
3. **`<match>`** prints the result to stdout.

**Why a sidecar?** The service does not know that Fluentd exists. The log destination can be changed in `fluent.conf` without changing or rebuilding the C# code. Strictly, a sidecar belongs to one service. Here Fluentd can read the whole Docker log folder, and the filter limits it to our service.

### Try it

Requires `.env` (see [week 45](SecurityW45.md#5-where-the-secrets-live)) and the fix for the log tag below.

```powershell
docker compose up --build -d
docker compose logs fluentd --tail 20
```

The API's log lines, for example `Now listening on: http://[::]:8080`, should appear in **Fluentd's** log.

Forwarding to a real central system was optional and is not implemented.

---

## Task 02 – GraphQL presentation layer

GraphQL is a second presentation layer beside the REST controller. Both use the same `ChannelService`, so the business logic exists in one place.

```mermaid
flowchart LR
    R[REST /api/channels] --> S[ChannelService]
    G[GraphQL /graphql] --> S
    S --> D[(SQL Server)]
```

It is built with HotChocolate 16 and registered in [Program.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Program.cs).

| GraphQL field | Type | Service method |
| --- | --- | --- |
| `channels` | Query | `GetChannelsAsync` |
| `channelById(channelId)` | Query | `GetChannelByIdAsync` |
| `createChannel(input)` | Mutation | `CreateChannelAsync` |
| `updateChannel(channelId, input)` | Mutation | `UpdateChannelAsync` |
| `deleteChannel(channelId)` | Mutation | `DeleteChannelAsync` |

Source: [ChannelQuery.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/GraphQL/ChannelQuery.cs) and [ChannelMutation.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/GraphQL/ChannelMutation.cs).

**Why GraphQL?** REST always returns the whole channel. With GraphQL, the client selects the fields it needs and can combine several queries in one request.

### Examples

```graphql
mutation {
  createChannel(input: {
    serverId: "11111111-1111-1111-1111-111111111111"
    title: "general"
    type: "Text"
    categories: "Info"
    userRoles: "member"
    visibility: true
    writeRights: "member"
    description: "Test"
  }) { id title }
}
```

```graphql
query {
  channels { title type }
}
```

When the API runs locally with the `http` profile and the endpoint is mapped, the Nitro UI is at `http://localhost:5041/graphql`.

### Differences from the Moodle example

- The classes and methods are not `static`. With a static `CreateChannel`, HotChocolate found no fields in `ChannelMutation`, and the API stopped at startup.
- There is no `GetUserChannels`, because the service does not store which users belong to which channels.

---

## Missing on main

Checked against `main` at commit `41fd45d`. Remove each row when it is fixed.

| Part | Problem | Fix |
| --- | --- | --- |
| Fluentd | The filter requires the tag `channel-management-api`, but Compose does not set it, so the API's logs are filtered out | Add `options: tag: channel-management-api` under `logging` for `channel-management-api` |
| GraphQL | No endpoint is mapped: `/graphql` returns 404 | Add `app.MapGraphQL();` after `app.MapControllers();` |
| GraphQL | The resolvers ask for a service named `channelService`, which is not registered: "Unexpected Execution Error" | Add `AddKeyedScoped<ChannelService>("channelService")` beside the existing `AddScoped`, or use `[Service]` without a name |

### Test results

GraphQL was tested on a temporary copy of that commit with the InMemory database:

| Version | Result |
| --- | --- |
| `main` unchanged | `/graphql` returns 404 |
| With `MapGraphQL()` | Queries and mutations return "Unexpected Execution Error" |
| With `MapGraphQL()` and the named service | All five fields in the table above work |

The sidecar was tested in Docker on 3 December 2026 with an earlier version that had the log tag: the API's logs, including one from `ChannelService`, reached Fluentd's console. The current Compose file has not been run again.

## Known limitations

- **GraphQL has no authorization.** `[Authorize]` is only on the REST controller. Once `/graphql` is mapped, channels can be read, created and deleted without a token.
- **GraphQL does not validate input.** REST rejects an empty title or an unknown channel type. `createChannel` accepts both.
- An unknown `channelId` throws an `InvalidOperationException`, so the client does not normally see the text "Channel not found".
- .NET's default console format splits one log entry over several lines, and Fluentd handles each line as a separate log. `builder.Logging.AddJsonConsole()` would keep them together.
