using WorkerTemplate.Models;

namespace WorkerTemplate.Interfaces;

public interface ITxnService
{
    Task<RabbitmqHandlerResult> ProcessMessageAsync(
        TxnMsg payload,
        int retryCount,
        CancellationToken cancellationToken = default);
}