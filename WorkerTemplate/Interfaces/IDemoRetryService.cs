using WorkerTemplate.Models;

namespace WorkerTemplate.Interfaces;

public interface IDemoRetryService
{
    Task<RabbitmqHandlerResult> ProcessMessageWithRetryAsync(string payload, int retryCount);
}
