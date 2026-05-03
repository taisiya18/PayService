using PaymentsService.Models;

namespace PaymentsService.Services;

public interface IMessageQueueService
{
    Task PublishMessageAsync(string exchange, string routingKey, object message, string? messageType = null);
    Task StartConsumingAsync();
    Task ProcessInboxMessageAsync(InboxMessage inboxMessage, IServiceProvider serviceProvider);
    void StopConsuming();
}

