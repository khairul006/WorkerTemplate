using WorkerTemplate.Models;

namespace WorkerTemplate.Interfaces;

public interface IPersistorService
{
    Task<RabbitmqHandlerResult> SaveToDbAsync(
        TxnResponsePst payload,
        int retryCount,
        CancellationToken cancellationToken = default);
}
