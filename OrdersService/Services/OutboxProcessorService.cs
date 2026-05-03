using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using OrdersService.Data;
using OrdersService.Models;
using OrdersService.Services;

namespace OrdersService.Services;

public class OutboxProcessorService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OutboxProcessorService> _logger;
    private readonly TimeSpan _processingInterval = TimeSpan.FromSeconds(5);

    public OutboxProcessorService(
        IServiceProvider serviceProvider,
        ILogger<OutboxProcessorService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
                var messageQueueService = scope.ServiceProvider.GetRequiredService<IMessageQueueService>();

                // Transactional Outbox - часть 2: вычитываем неотправленные сообщения
                var unsentMessages = await dbContext.OutboxMessages
                    .Where(m => !m.IsSent)
                    .OrderBy(m => m.CreatedAt)
                    .Take(10)
                    .ToListAsync(stoppingToken);

                foreach (var message in unsentMessages)
                {
                    try
                    {
                        await messageQueueService.PublishMessageAsync(
                            "",
                            "order_payment_queue",
                            JsonConvert.DeserializeObject(message.Payload)!,
                            message.MessageType);

                        message.IsSent = true;
                        message.SentAt = DateTime.UtcNow;
                        await dbContext.SaveChangesAsync(stoppingToken);

                        _logger.LogInformation("Outbox message {MessageId} sent with type {Type}", message.Id, message.MessageType);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error sending outbox message {MessageId}", message.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in outbox processor");
            }

            await Task.Delay(_processingInterval, stoppingToken);
        }
    }
}

