using Microsoft.EntityFrameworkCore;
using PaymentsService.Data;
using PaymentsService.Models;
using PaymentsService.Services;

namespace PaymentsService.Services;

public class InboxProcessorService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<InboxProcessorService> _logger;
    private readonly TimeSpan _processingInterval = TimeSpan.FromSeconds(5);

    public InboxProcessorService(
        IServiceProvider serviceProvider,
        ILogger<InboxProcessorService> logger)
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
                var dbContext = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
                var messageQueueService = scope.ServiceProvider.GetRequiredService<IMessageQueueService>();

                // Обрабатываем необработанные сообщения из inbox
                var unprocessedMessages = await dbContext.InboxMessages
                    .Where(m => !m.IsProcessed)
                    .OrderBy(m => m.ReceivedAt)
                    .Take(10)
                    .ToListAsync(stoppingToken);

                if (unprocessedMessages.Any())
                {
                    _logger.LogInformation("Found {Count} unprocessed inbox messages", unprocessedMessages.Count);
                }

                foreach (var message in unprocessedMessages)
                {
                    try
                    {
                        await messageQueueService.ProcessInboxMessageAsync(message, scope.ServiceProvider);
                        _logger.LogInformation("Processed inbox message {MessageId} from background processor", message.Id);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error processing inbox message {MessageId}", message.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in inbox processor");
            }

            await Task.Delay(_processingInterval, stoppingToken);
        }
    }
}

