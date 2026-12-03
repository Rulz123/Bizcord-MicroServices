namespace ChannelManagement.Api.Shared.Sagas;

public interface ISagaStateRepository
{
    Task<SagaState?> GetSagaStateAsync(Guid sagaId, CancellationToken cancellationToken = default);
    Task SaveSagaStateAsync(SagaState sagaState, CancellationToken cancellationToken = default);
}