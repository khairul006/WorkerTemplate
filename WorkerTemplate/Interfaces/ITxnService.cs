using WorkerTemplate.Models;

namespace WorkerTemplate.Interfaces;

public interface ITxnService
{
    Task<RabbitmqHandlerResult> ProcessLPPMessageAsync(TxnLPPMsg payload, int retryCount);
}