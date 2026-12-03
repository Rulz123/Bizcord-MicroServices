# Messaging

## Overview

ChannelManagement bruger RabbitMQ gennem `IMessageClient`. På `main` er
`ChannelQueryResponder` registreret som baggrundsservice og besvarer request/reply.
`ChannelService` publicerer ikke kanal-events. `MessagePostedHandler` findes og
har en lokal test, men er ikke registreret eller tilmeldt som subscriber i
`Program.cs`. Se [README](../README.md) for opsætning og testkommandoer.

## Architecture

```mermaid
flowchart TD
    A[Controllers / services / handlers] --> B[IMessageClient]
    B --> R[ResilientMessageClient]
    R --> C[MessageClient / EasyNetQ]
    C --> D[(RabbitMQ)]
```

| Component               | Responsibility                                                                                  |
| ----------------------- | ----------------------------------------------------------------------------------------------- |
| `IMessageClient` | `PublishAsync`, `SubscribeAsync`, `RequestAsync` og `RespondAsync`. |
| `MessageClient` | Adapter til EasyNetQs pub/sub og RPC. |
| `AddMessageClient` | Registrerer EasyNetQ, `MessageClient` og dekoratoren `ResilientMessageClient`; forbindelsesstrengen kommer fra `Program.cs`. |
| `Messaging/Events` | `ChannelCreated`, `ChannelUpdated` og `ChannelDeleted` er defineret, men bruges ikke af CRUD-servicen. |
| `MessagePostedHandler` | Øger `Channels.newMessageCount`, gemmer og publicerer en `MessagePostedEvent` med `ProcessedAt`. |
| `ChannelQueryResponder` | Besvarer `ChannelsAndCategoriesRequest` med kanaler grupperet efter kategori for det ønskede `ServerId`. |

## Messages

`MessagePostedEvent` indeholder `MessageId`, `ChannelId`, `AuthorId`, `Content`,
`PostedAt` og det valgfrie `ProcessedAt`. Handleren bevarer de fem første felter
og sætter `ProcessedAt` til UTC. Den eksterne producent og consumer er ikke
implementeret her. Request/reply-kontrakterne findes i
[Messaging/Requests](../apps/channel-management-microservice/src/ChannelManagement.Api/Messaging/Requests).

## Design decisions

- **Interface over EasyNetQ.** The assignment requires that the broker can be
  swapped. The interface only uses concepts all brokers share (publish,
  subscribe, request/reply) and no RabbitMQ terms such as exchanges or routing
  keys, so a Kafka adapter could implement it.
- **Message classes, not EF entities.** Entities have navigation properties that
  can cause serialization loops and would tie consumers to the database schema.
- **Serialization by EasyNetQ.** Messages are serialized by the serializer
  registered in `AddMessageClient`; contract tests pin the JSON field names.
  `JsonMessageSerializer` findes separat, men bruges ikke af `MessageClient`.
- **Scope pr. RPC-kald.** `ChannelQueryResponder` opretter et DI-scope pr.
  forespørgsel. `MessagePostedHandler` får derimod sin context i konstruktøren.

## Testing

- Message contract tests (`MessagePostedContractTests`) and the handler test
  are described in the README, sections "Message contract tests" and
  "Message-count migration and handler test".
- These are local tests: they don't verify real broker delivery.

## Known limitations

- Ingen outbox eller deduplikering: handleren gemmer før publicering, og samme
  besked behandlet to gange kan øge tælleren to gange.
- RPC filtrerer på `ServerId`, ikke på den enkelte brugers medlemskab.
- [Uge 44](FailurePointsW44.md) beskriver retry, circuit breaker og fallback.
  En publicering, der opgives, logges og tælles, men gemmes ikke til senere levering.

Kildegrundlag: [MessageServiceExtension.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Messaging/MessageServiceExtension.cs),
[MessagePostedHandler.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Messaging/MessagePostedHandler.cs)
og [ChannelService.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Services/ChannelService.cs).

## Uge 46: Workspace-sletning med saga

Gruppens beslutning er, at sletningen **ikke kan fortrydes**. Beskeder om fejl
og manuel opfølgning er ikke undo. Det tidligere [designnotat](../sagas%20design.txt)
nævner gendannelse fra arkiv og afbrydelse af purge; det er historiske forslag,
ikke implementerede kompensationer eller den gældende beslutning.

`SagaOrchestrator` ligger i
[WorkspaceDeletionSagaState.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Shared/Sagas/WorkspaceDeletionSagaState.cs).
Den bruger den eksisterende `IMessageClient` og egen koordinering, som labbets
brødtekst lægger op til. Rebus er ikke en forudsætning. Orchestration samler
rækkefølge og fejlbehandling ét sted; ved choreography ville deltagerne selv
reagere på hinandens events. Her modtager samme klasse alle trinbeskeder.

### Happy path i skelettet

Tabellen viser den faktiske kæde af handlers, ikke kald til fungerende eksterne
services. Startbeskeden for næste trin er det foregående trins succes-event.
Der findes ikke særskilte startkommandoer til hvert delsystem.

| Trin / planlagt service | Startbesked | Succesbesked | Fejlbesked fra denne handler | Kompensation |
| --- | --- | --- | --- | --- |
| Varsling / User Management | `InitiateWorkspaceDeletion` | `NotifyUsersSuccess` | `NotifyUsersFailure` | En rettende besked er mulig, men ikke implementeret; sendt varsling kan ikke trækkes tilbage. |
| Afslut opkald / Streaming-VOIP | `NotifyUsersSuccess` | `TerminateCallsSuccess` | `TerminateCallsFailure` | Et afsluttet opkald kan ikke genskabes; manuel orientering er kun en kommentar. |
| Arkivér kanaler / Channel Management | `TerminateCallsSuccess` | `ArchiveChannelSuccess` | `TerminateCallsFailure` | Ingen undo; koden bruger fejlagtigt forrige trins fejltype og flag. |
| Purge / File Sharing | `ArchiveChannelSuccess` | `DeleteFilesSuccess` | `ArchiveChannelFailure` | Permanent slettede filer kan ikke genskabes; også her bruges forrige trins fejltype og flag. |
| Afslut filtrin | `DeleteFilesSuccess` | `DeletionSuccessNotification` | `DeleteFilesFailure` | Ingen gendannelse. Kommentar omtaler endnu en filsletning, men ingen filer slettes. |
| Slutbesked / Notification | `DeletionSuccessNotification` | Ingen ny succesbesked | `DeletionFailureNotification` | Orientering kan principielt forsøges igen, men retry er ikke implementeret. |

Alle egentlige handlinger, fx varsling, opkaldsstop og arkivering, er kommentarer.
Koden ændrer `SagaState`, kalder repository-interfacet og publicerer events.
Der er heller ingen implementeret ventetid på 60 sekunder fra designnotatet.

```mermaid
flowchart LR
    S[InitiateWorkspaceDeletion] --> O[SagaOrchestrator: ikke registreret]
    O --> R[ISagaStateRepository: kun interface]
    O --> M[IMessageClient: rigtig brokeradapter]
    M --> B[(RabbitMQ)]
    O -. "kun kommentarer, ingen servicekald" .-> U[User Management / VOIP]
    O -. "kun kommentarer, ingen servicekald" .-> C[Channel / Files / Notification]
```

Der er ingen kørende deltagere eller mocks til sagaen i denne branch. Diagrammet
viser grænserne og de manglende forbindelser, ikke et verificeret distribueret flow.

### Tilstand, fejl og gentagne beskeder

- `InitiateWorkspaceDeletion` opretter et `SagaId`; efterfølgende events kopierer
  det sammen med `WorkspaceId`. `SagaState` har trin, tidsstempler, flags og fejltekst.
- `ISagaStateRepository` har kun `GetSagaStateAsync` og `SaveSagaStateAsync`.
  Ingen konkret implementering, database-mapping, DI-registrering eller saga-
  subscriptions findes i `Program.cs`. Vedvarende tilstand er derfor ikke påvist.
- Start-handleren ignorerer et allerede kendt `SagaId`. Det er ikke en atomisk
  deduplikering: to samtidige starter kan begge læse "findes ikke". Senere
  handlers kontrollerer ikke forventet trin, dubletter eller om `WorkspaceId` matcher.
- Fejlhandlers gemmer hovedsageligt et trinnavn eller en fejltekst og stopper
  kæden. Adminbeskeder og gendannelse står kun i kommentarer. Flere opslag ligger
  uden for `try`, og fejl under ekstra gemninger/publicering kan slippe ud.
- Der er ingen saga-timeout, genoptagelse efter genstart, saga-retry eller outbox.
  Brokeradapterens retry er ikke saga-retry. Dens publish-fallback kan sluge en
  leveringsfejl, så sagaen tror, at næste event er sendt, selv om forløbet går i stå.

**Beviser:** [SagaContracts.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Shared/Contracts/SagaContracts.cs),
[SagaState.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Shared/Sagas/SagaState.cs)
og [ISagaStateRepository.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Shared/Sagas/ISagaStateRepository.cs).
Saga-tests, happy-path-kørsel og failure-path-kørsler på denne `main`: **Ikke dokumenteret**.
Lokale kontrakt- og handler-tests ovenfor er ikke bevis for sagaen.
