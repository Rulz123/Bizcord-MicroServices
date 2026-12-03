using ChannelManagement.Api.Messaging;
using ChannelManagement.Api.Shared.Sagas;

public class SagaOrchestrator :
IMessageHandler<InitiateWorkspaceDeletion>,
IMessageHandler<NotifyUsersSuccess>,
IMessageHandler<NotifyUsersFailure>,
IMessageHandler<TerminateCallsSuccess>,
IMessageHandler<TerminateCallsFailure>,
IMessageHandler<ArchiveChannelSuccess>,
IMessageHandler<ArchiveChannelFailure>,
IMessageHandler<DeleteFilesSuccess>,
IMessageHandler<DeleteFilesFailure>,
IMessageHandler<DeletionSuccessNotification>,
IMessageHandler<DeletionFailureNotification>
{
    private readonly IMessageClient _messageClient;
    private readonly ISagaStateRepository _sagaStateRepository;

    public SagaOrchestrator(IMessageClient messageClient, ISagaStateRepository sagaStateRepository)
    {
        _messageClient = messageClient;
        _sagaStateRepository = sagaStateRepository;
    }

    public async Task Handle(InitiateWorkspaceDeletion message, CancellationToken cancellationToken)
    {
        if (await _sagaStateRepository.GetSagaStateAsync(message.SagaId, cancellationToken) != null)
        {
            // Saga already exists, ignore the message
            return;
        }
        var state = new SagaState
        {
            SagaId = message.SagaId,
            WorkspaceId = message.WorkspaceId,
            CurrentStep = nameof(InitiateWorkspaceDeletion),
            CreatedAt = message.RequestedAt,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            //Code running for notifying users about the workspace deletion
            state.NotifyUsersCompleted = true;
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);

            await _messageClient.PublishAsync(new NotifyUsersSuccess
            {
                SagaId = message.SagaId,
                WorkspaceId = message.WorkspaceId,
                RequestedAt = DateTime.UtcNow,
                CompletedAt = DateTime.UtcNow
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            state.NotifyUsersCompleted = false;
            await _messageClient.PublishAsync(new NotifyUsersFailure
            {
                SagaId = message.SagaId,
                WorkspaceId = message.WorkspaceId,
                ErrorMessage = $"Error saving saga state: {ex.Message}",
                RequestedAt = DateTime.UtcNow
            }, cancellationToken);
        }
    }

    public async Task Handle(NotifyUsersSuccess message, CancellationToken cancellationToken)
    {
        if (await _sagaStateRepository.GetSagaStateAsync(message.SagaId, cancellationToken) != null)
        {
            // Saga already exists, ignore the message
            return;
        }

        var state = new SagaState
        {
            SagaId = message.SagaId,
            WorkspaceId = message.WorkspaceId,
            CurrentStep = nameof(NotifyUsersSuccess),
            CreatedAt = message.RequestedAt,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            //Code running for terminating calls in the workspace
            state.TerminateCallsCompleted = true;
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);

            await _messageClient.PublishAsync(new TerminateCallsSuccess
            {
                SagaId = message.SagaId,
                WorkspaceId = message.WorkspaceId,
                RequestedAt = DateTime.UtcNow,
                CompletedAt = DateTime.UtcNow
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            state.TerminateCallsCompleted = false;
            await _messageClient.PublishAsync(new NotifyUsersFailure
            {
                SagaId = message.SagaId,
                WorkspaceId = message.WorkspaceId,
                ErrorMessage = $"Error saving saga state: {ex.Message}",
                RequestedAt = DateTime.UtcNow
            }, cancellationToken);
        }
    }

    public async Task Handle(NotifyUsersFailure message, CancellationToken cancellationToken)
    {
        if (await _sagaStateRepository.GetSagaStateAsync(message.SagaId, cancellationToken) != null)
        {
            // Saga already exists, ignore the message
            return;
        }
        var state = new SagaState
        {
            SagaId = message.SagaId,
            WorkspaceId = message.WorkspaceId,
            CurrentStep = nameof(NotifyUsersFailure),
            CreatedAt = message.RequestedAt,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            //Code for sending a failure message to admin so admin can notify users
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
        }
        catch (Exception ex)
        {
            state.ErrorMessage = $"Error saving saga state: {ex.Message}. Deletion cancelled";
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
            throw; // Rethrow the exception to ensure the message is not acknowledged
        }

    }


    public async Task Handle(TerminateCallsSuccess message, CancellationToken cancellationToken)
    {
        if (await _sagaStateRepository.GetSagaStateAsync(message.SagaId, cancellationToken) != null)
        {
            // Saga already exists, ignore the message
            return;
        }
        var state = new SagaState
        {
            SagaId = message.SagaId,
            WorkspaceId = message.WorkspaceId,
            CurrentStep = nameof(TerminateCallsSuccess),
            CreatedAt = message.RequestedAt,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            //Code for Archiving the channel after terminating calls in the workspace
            state.TerminateCallsCompleted = true;
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);

            await _messageClient.PublishAsync(new ArchiveChannelSuccess
            {
                SagaId = message.SagaId,
                WorkspaceId = message.WorkspaceId,
                RequestedAt = DateTime.UtcNow,
                CompletedAt = DateTime.UtcNow
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            state.TerminateCallsCompleted = false;
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
            await _messageClient.PublishAsync(new TerminateCallsFailure
            {
                SagaId = message.SagaId,
                WorkspaceId = message.WorkspaceId,
                ErrorMessage = $"Error saving saga state: {ex.Message}",
                RequestedAt = DateTime.UtcNow
            }, cancellationToken);
        }

    }

    public async Task Handle(TerminateCallsFailure message, CancellationToken cancellationToken)
    {
        if (await _sagaStateRepository.GetSagaStateAsync(message.SagaId, cancellationToken) != null)
        {
            // Saga already exists, ignore the message
            return;
        }
        var state = new SagaState
        {
            SagaId = message.SagaId,
            WorkspaceId = message.WorkspaceId,
            CurrentStep = nameof(TerminateCallsFailure),
            CreatedAt = message.RequestedAt,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            //Code for notifying admin about the failure, and that admin needs to notify participants manually
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
        }
        catch (Exception ex)
        {
            // Log the exception
            state.ErrorMessage = $"Error saving saga state: {ex.Message}. Deletion cancelled";
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
            throw; // Rethrow the exception to ensure the message is not acknowledged
        }
    }

    public async Task Handle(ArchiveChannelSuccess message, CancellationToken cancellationToken)
    {
        if (await _sagaStateRepository.GetSagaStateAsync(message.SagaId, cancellationToken) != null)
        {
            // Saga already exists, ignore the message
            return;
        }
        var state = new SagaState
        {
            SagaId = message.SagaId,
            WorkspaceId = message.WorkspaceId,
            CurrentStep = nameof(ArchiveChannelSuccess),
            CreatedAt = message.RequestedAt,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            //code for purging files after archiving the channel
            state.ArchiveChannelCompleted = true;
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);

            await _messageClient.PublishAsync(new DeleteFilesSuccess
            {
                SagaId = message.SagaId,
                WorkspaceId = message.WorkspaceId,
                RequestedAt = DateTime.UtcNow,
                CompletedAt = DateTime.UtcNow
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            // Log the exception
            state.ArchiveChannelCompleted = false;
            await _messageClient.PublishAsync(new ArchiveChannelFailure
            {
                SagaId = message.SagaId,
                WorkspaceId = message.WorkspaceId,
                ErrorMessage = $"Error saving saga state: {ex.Message}",
                RequestedAt = DateTime.UtcNow
            }, cancellationToken);
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
            throw; // Rethrow the exception to ensure the message is not acknowledged
        }
    }

    public async Task Handle(ArchiveChannelFailure message, CancellationToken cancellationToken)
    {
        if (await _sagaStateRepository.GetSagaStateAsync(message.SagaId, cancellationToken) != null)
        {
            // Saga already exists, ignore the message
            return;
        }
        var state = new SagaState
        {
            SagaId = message.SagaId,
            WorkspaceId = message.WorkspaceId,
            CurrentStep = nameof(ArchiveChannelFailure),
            CreatedAt = message.RequestedAt,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            //Code for stopping achivation and deletion, and restore what can be restored
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
        }
        catch (Exception ex)
        {
            // Send error message to admin
            state.ErrorMessage = $"Error saving saga state: {ex.Message}. Deletion cancelled";
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
            throw; // Rethrow the exception to ensure the message is not acknowledged
        }
    }

    public async Task Handle(DeleteFilesSuccess message, CancellationToken cancellationToken)
    {
        if (await _sagaStateRepository.GetSagaStateAsync(message.SagaId, cancellationToken) != null)
        {
            // Saga already exists, ignore the message
            return;
        }
        var state = new SagaState
        {
            SagaId = message.SagaId,
            WorkspaceId = message.WorkspaceId,
            CurrentStep = nameof(DeleteFilesSuccess),
            CreatedAt = message.RequestedAt,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            //Code for deleting attached files after archiving the channel
            state.DeleteFilesCompleted = true;
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);

            await _messageClient.PublishAsync(new DeletionSuccessNotification
            {
                SagaId = message.SagaId,
                WorkspaceId = message.WorkspaceId,
                RequestedAt = DateTime.UtcNow,
                CompletedAt = DateTime.UtcNow
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            // Log the exception
            state.ErrorMessage = $"Error saving saga state: {ex.Message}. Deletion cancelled";
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);

            await _messageClient.PublishAsync(new DeleteFilesFailure
            {
                SagaId = message.SagaId,
                WorkspaceId = message.WorkspaceId,
                ErrorMessage = $"Error saving saga state: {ex.Message}",
                RequestedAt = DateTime.UtcNow
            }, cancellationToken);
            throw; // Rethrow the exception to ensure the message is not acknowledged
        }
    }

    public async Task Handle(DeleteFilesFailure message, CancellationToken cancellationToken)
    {
        if (await _sagaStateRepository.GetSagaStateAsync(message.SagaId, cancellationToken) != null)
        {
            // Saga already exists, ignore the message
            return;
        }
        var state = new SagaState
        {
            SagaId = message.SagaId,
            WorkspaceId = message.WorkspaceId,
            CurrentStep = nameof(DeleteFilesFailure),
            CreatedAt = message.RequestedAt,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            //Stop deletion and restore what can be restored, send error message to admin
            state.ErrorMessage = $"Error deleting files: {message.ErrorMessage}. Deletion cancelled";
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
        }
        catch (Exception ex)
        {
            // Log the exception
            state.ErrorMessage = $"Error saving saga state: {ex.Message}. Deletion cancelled";
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
            throw; // Rethrow the exception to ensure the message is not acknowledged
        }
    }

    public async Task Handle(DeletionSuccessNotification message, CancellationToken cancellationToken)
    {
        if (await _sagaStateRepository.GetSagaStateAsync(message.SagaId, cancellationToken) != null)
        {
            // Saga already exists, ignore the message
            return;
        }
        var state = new SagaState
        {
            SagaId = message.SagaId,
            WorkspaceId = message.WorkspaceId,
            CurrentStep = nameof(DeletionSuccessNotification),
            CreatedAt = message.RequestedAt,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            //Code for sending a success message to admin so admin can notify users about the successful deletion
            state.DeleteFilesCompleted = true;
            state.UpdatedAt = DateTime.UtcNow;
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
        }
        catch (Exception ex)
        {
            // Log the exception
            state.ErrorMessage = $"Error saving saga state: {ex.Message}. Deletion completed but notification to admin failed";
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
            await _messageClient.PublishAsync(new DeletionFailureNotification
            {
                SagaId = message.SagaId,
                WorkspaceId = message.WorkspaceId,
                ErrorMessage = $"Error saving saga state: {ex.Message}. Deletion completed but notification to admin failed",
                RequestedAt = DateTime.UtcNow
            }, cancellationToken);
            throw; // Rethrow the exception to ensure the message is not acknowledged
        }
    }

    public async Task Handle(DeletionFailureNotification message, CancellationToken cancellationToken)
    {
        if (await _sagaStateRepository.GetSagaStateAsync(message.SagaId, cancellationToken) != null)
        {
            // Saga already exists, ignore the message
            return;
        }
        var state = new SagaState
        {
            SagaId = message.SagaId,
            WorkspaceId = message.WorkspaceId,
            CurrentStep = nameof(DeletionFailureNotification),
            CreatedAt = message.RequestedAt,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            //Sends error message to admin
            state.ErrorMessage = "Check error log for details";
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
        }
        catch (Exception ex)
        {
            // Log the exception
            state.ErrorMessage = $"Error saving saga state: {ex.Message}. Deletion completed but notification to admin failed";
            await _sagaStateRepository.SaveSagaStateAsync(state, cancellationToken);
            throw; // Rethrow the exception to ensure the message is not acknowledged
        }
    }
}