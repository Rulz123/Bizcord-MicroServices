# ChannelManagement – Workspace deletion saga (week 46)

Tasks: **01 Saga workflow scenarios** and **02 Implement the Saga pattern in .NET**.

Chosen scenario: **a workspace is deleted by its last admin**.

**Status:** the messages, the saga state and the orchestrator are written as a skeleton with mock steps. The saga is not connected to the running application yet, see [Status and missing parts](#status-and-missing-parts).

## Why this scenario

Archiving all channels in a workspace is a natural job for ChannelManagement, because every channel already has a `serverId`. The scenario also contains steps that cannot be undone, which is the interesting part of a saga.

A saga is needed because the deletion crosses several services with their own databases. One shared database transaction is not possible, so each step is completed separately, and a failure is handled by a **compensating action** instead of a rollback.

## Design: orchestration

We use **orchestration**: one class, `SagaOrchestrator`, decides what happens next. With choreography, each service would react to the others' events, and the order would be spread over many services. With five steps in a fixed order, one central place is easier to follow.

The orchestrator uses our existing `IMessageClient` (EasyNetQ/RabbitMQ) and not Rebus, so the project keeps one messaging library.

| File | Content |
| --- | --- |
| [SagaContracts.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Shared/Contracts/SagaContracts.cs) | The start message plus a success and a failure message per step |
| [SagaState.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Shared/Sagas/SagaState.cs) | Current step, completed flags, timestamps and error message |
| [ISagaStateRepository.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Shared/Sagas/ISagaStateRepository.cs) | Interface for loading and saving the state |
| [WorkspaceDeletionSagaState.cs](../apps/channel-management-microservice/src/ChannelManagement.Api/Shared/Sagas/WorkspaceDeletionSagaState.cs) | `SagaOrchestrator`, with one handler per message |
| [sagas design.txt](../sagas%20design.txt) | The original design notes |

## Steps and compensation

This is the **design**. The actual work in each step is still a comment in the code.

| # | Step (owner) | Success message | Failure message | Compensation |
| --- | --- | --- | --- | --- |
| 1 | Warn all members, 60 seconds (User Management) | `NotifyUsersSuccess` | `NotifyUsersFailure` | Send a follow-up: the deletion was cancelled |
| 2 | Terminate active calls (Streaming/VOIP) | `TerminateCallsSuccess` | `TerminateCallsFailure` | Not possible. Participants are informed manually |
| 3 | Archive channels and history (ChannelManagement) | `ArchiveChannelSuccess` | `ArchiveChannelFailure` | Restore the channels from the archive |
| 4 | Delete workspace files (File Sharing) | `DeleteFilesSuccess` | `DeleteFilesFailure` | Cancel the purge if it is still running. Deleted files are lost |
| 5 | Send the final notification (Notification) | `DeletionSuccessNotification` | `DeletionFailureNotification` | Not possible. A sent message cannot be unsent |

### Happy path

```mermaid
flowchart TD
    A[InitiateWorkspaceDeletion] --> B[NotifyUsersSuccess]
    B --> C[TerminateCallsSuccess]
    C --> D[ArchiveChannelSuccess]
    D --> E[DeleteFilesSuccess]
    E --> F[DeletionSuccessNotification]
```

Each handler loads the state by `SagaId`, updates `CurrentStep`, saves, and publishes the next message. `SagaId` is copied to every message, so all messages can be connected to the same deletion.

### Failure path

When a step fails, its handler publishes the failure message instead of the next success message. The failure handler saves the failed step in `SagaState`, and the chain stops. Informing the admin and running the compensation are still comments in the code.

## The hard question: a purge that is still running

> File purge is async and may take minutes. How do you compensate a step that is still in progress when a later step fails?

- The purge needs its own status (pending, running, cancelled, completed) and must check for cancellation between batches.
- Compensation must wait until the purge confirms that it has stopped. Otherwise deletion and restore run at the same time.
- Files that are already gone cannot be restored. A **soft delete**, where files are only marked and physically removed later, would make the step possible to undo.

None of this is implemented. It is our answer to the design question.

## Status and missing parts

| Part | Status |
| --- | --- |
| Message contracts, state class, orchestrator handlers | Written |
| Work inside the steps (warn, end calls, archive, purge, notify) | Mock: comments only |
| Compensating actions | Designed, not implemented |
| Implementation of `ISagaStateRepository` | Missing: only the interface exists |
| Registration and message subscriptions in `Program.cs` | Missing: the saga never starts |
| Saga tests | Missing |

Known issues in the skeleton:

- The handler for `TerminateCallsSuccess` performs the archive step, but on an error it publishes `TerminateCallsFailure` instead of `ArchiveChannelFailure`. The handler for `ArchiveChannelSuccess` has the same shift: it performs the purge, but reports `ArchiveChannelFailure`.
- `ResilientMessageClient.PublishAsync` logs a failed publish without throwing (see [week 44](FailurePointsW44.md)). If RabbitMQ is down, the saga can therefore stop between two steps without reaching its failure handler.
- Only the start message is checked for duplicates. If a later message is delivered twice, its step runs twice.
- There is no timeout for a saga that never receives its next message.
