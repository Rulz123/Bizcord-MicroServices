public class InitiateWorkspaceDeletion
{
    public Guid SagaId { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
}

public class NotifyUsersSuccess
{
    public Guid SagaId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public DateTime RequestedAt { get; set; }
}

public class NotifyUsersFailure
{
    public Guid SagaId { get; set; }
    public Guid WorkspaceId { get; set; }    
    public string ErrorMessage { get; set; } = null!;   
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public DateTime RequestedAt { get; set; }
}

public class TerminateCallsSuccess
{
    public Guid SagaId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public DateTime RequestedAt { get; set; }
}           

public class TerminateCallsFailure
{
    public Guid SagaId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string ErrorMessage { get; set; } = null!;
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public DateTime RequestedAt { get; set; }
}

public class ArchiveChannelSuccess
{
    public Guid SagaId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public DateTime RequestedAt { get; set; }
}

public class ArchiveChannelFailure
{
    public Guid SagaId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string ErrorMessage { get; set; } = null!;
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public DateTime RequestedAt { get; set; }
}

public class DeleteFilesSuccess
{
    public Guid SagaId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public DateTime RequestedAt { get; set; }
}

public class DeleteFilesFailure
{
    public Guid SagaId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string ErrorMessage { get; set; } = null!;
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public DateTime RequestedAt { get; set; }
}

public class DeletionSuccessNotification
{
    public Guid SagaId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public DateTime RequestedAt { get; set; }
}

public class DeletionFailureNotification
{
    public Guid SagaId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string ErrorMessage { get; set; } = null!;
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public DateTime RequestedAt { get; set; }
}