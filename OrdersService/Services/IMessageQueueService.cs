namespace OrdersService.Services;

public interface IMessageQueueService
{
    Task PublishMessageAsync(string exchange, string routingKey, object message, string? messageType = null);
    Task StartConsumingAsync();
    void StopConsuming();
}

