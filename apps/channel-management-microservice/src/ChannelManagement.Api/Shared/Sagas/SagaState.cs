public class SagaState
{
    public Guid SagaId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string CurrentStep { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? ErrorMessage { get; set; }
    public bool NotifyUsersCompleted { get; set; }
    public bool TerminateCallsCompleted { get; set; }
    public bool ArchiveChannelCompleted { get; set; }
    public bool DeleteFilesCompleted { get; set; }
}