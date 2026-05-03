using System.Text;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using PaymentsService.Data;
using PaymentsService.Models;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace PaymentsService.Services;

public class MessageQueueService : IMessageQueueService, IDisposable
{
    private readonly IConnection _connection;
    private readonly IModel _channel;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<MessageQueueService> _logger;
    private readonly string _orderPaymentQueue = "order_payment_queue";
    private readonly string _paymentStatusExchange = "payment_status_exchange";
    private readonly string _paymentStatusQueue = "payment_status_queue";

    public MessageQueueService(
        IConnection connection,
        IServiceProvider serviceProvider,
        ILogger<MessageQueueService> logger)
    {
        _connection = connection;
        _channel = _connection.CreateModel();
        _serviceProvider = serviceProvider;
        _logger = logger;

        // Настройка очередей
        _channel.QueueDeclare(_orderPaymentQueue, durable: true, exclusive: false, autoDelete: false);
        _channel.ExchangeDeclare(_paymentStatusExchange, ExchangeType.Topic, durable: true);
        _channel.QueueDeclare(_paymentStatusQueue, durable: true, exclusive: false, autoDelete: false);
        _channel.QueueBind(_paymentStatusQueue, _paymentStatusExchange, "payment.status.*");
    }

    public Task PublishMessageAsync(string exchange, string routingKey, object message, string? messageType = null)
    {
        var json = JsonConvert.SerializeObject(message);
        var body = Encoding.UTF8.GetBytes(json);

        var properties = _channel.CreateBasicProperties();
        properties.Persistent = true;
        properties.MessageId = Guid.NewGuid().ToString();
        if (!string.IsNullOrEmpty(messageType))
        {
            properties.Type = messageType;
        }

        _channel.BasicPublish(exchange: exchange, routingKey: routingKey, basicProperties: properties, body: body);
        _logger.LogInformation("Message published to {Exchange} with routing key {RoutingKey}, type {Type}", exchange, routingKey, messageType ?? "Unknown");
        return Task.CompletedTask;
    }

    public Task StartConsumingAsync()
    {
        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.Received += async (model, ea) =>
        {
            var body = ea.Body.ToArray();
            var message = Encoding.UTF8.GetString(body);
            var messageId = ea.BasicProperties.MessageId ?? Guid.NewGuid().ToString();

            _logger.LogInformation("Received message {MessageId} of type {Type}", messageId, ea.BasicProperties.Type);

            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

            try
            {
                // Transactional Inbox - часть 1: сохраняем сообщение в БД
                var inboxMessage = new InboxMessage
                {
                    Id = Guid.NewGuid(),
                    MessageId = messageId,
                    MessageType = ea.BasicProperties.Type ?? "Unknown",
                    Payload = message,
                    ReceivedAt = DateTime.UtcNow,
                    IsProcessed = false
                };

                dbContext.InboxMessages.Add(inboxMessage);
                await dbContext.SaveChangesAsync();

                // Transactional Inbox - часть 2: обрабатываем сообщение
                await ProcessInboxMessageAsync(inboxMessage, scope.ServiceProvider);

                _channel.BasicAck(ea.DeliveryTag, false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing message {MessageId}", messageId);
                _channel.BasicNack(ea.DeliveryTag, false, true);
            }
        };

        _channel.BasicConsume(queue: _orderPaymentQueue, autoAck: false, consumer: consumer);
        _logger.LogInformation("Started consuming from queue {Queue}", _orderPaymentQueue);
        return Task.CompletedTask;
    }

    public async Task ProcessInboxMessageAsync(InboxMessage inboxMessage, IServiceProvider serviceProvider)
    {
        if (inboxMessage.IsProcessed)
        {
            _logger.LogWarning("Message {MessageId} already processed", inboxMessage.MessageId);
            return;
        }

        var dbContext = serviceProvider.GetRequiredService<PaymentsDbContext>();
        var accountService = serviceProvider.GetRequiredService<IAccountService>();

        try
        {
            dynamic? messageData = JsonConvert.DeserializeObject(inboxMessage.Payload);
            if (messageData == null)
            {
                throw new InvalidOperationException("Failed to deserialize message");
            }

            // Если Type не был установлен, определяем его из payload (для обратной совместимости)
            string messageType = inboxMessage.MessageType;
            if (string.IsNullOrEmpty(messageType) || messageType == "Unknown")
            {
                // Пытаемся определить тип по содержимому
                try
                {
                    var testOrderId = messageData.OrderId?.ToString();
                    var testUserId = messageData.UserId?.ToString();
                    var testAmount = messageData.Amount;
                    if (!string.IsNullOrEmpty(testOrderId) && !string.IsNullOrEmpty(testUserId) && testAmount != null)
                    {
                        messageType = "OrderCreated";
                        _logger.LogInformation("Detected message type as OrderCreated from payload for message {MessageId}", inboxMessage.MessageId);
                    }
                }
                catch
                {
                    // Игнорируем ошибки при проверке
                }
            }

            _logger.LogInformation("Processing message {MessageId} with type {Type}", inboxMessage.MessageId, messageType);

            if (messageType == "OrderCreated")
            {
                Guid orderId = messageData.OrderId;
                Guid userId = messageData.UserId;
                decimal amount = messageData.Amount;

                // Проверяем идемпотентность через PaymentTransaction
                var existingTransaction = await dbContext.PaymentTransactions
                    .FirstOrDefaultAsync(t => t.OrderId == orderId && t.Status == "SUCCESS");

                if (existingTransaction != null)
                {
                    _logger.LogWarning("Payment for order {OrderId} already processed", orderId);
                    inboxMessage.IsProcessed = true;
                    inboxMessage.ProcessedAt = DateTime.UtcNow;
                    await dbContext.SaveChangesAsync();
                    return;
                }

                // Получаем или создаем транзакцию
                var transaction = await dbContext.PaymentTransactions
                    .FirstOrDefaultAsync(t => t.OrderId == orderId);

                if (transaction == null)
                {
                    var account = await accountService.GetAccountByUserIdAsync(userId);
                    if (account == null)
                    {
                        // Создаем fail событие
                        await CreatePaymentStatusEvent(dbContext, orderId, "FAILED", "Account not found");
                        inboxMessage.IsProcessed = true;
                        inboxMessage.ProcessedAt = DateTime.UtcNow;
                        await dbContext.SaveChangesAsync();
                        return;
                    }

                    transaction = new PaymentTransaction
                    {
                        Id = Guid.NewGuid(),
                        AccountId = account.Id,
                        OrderId = orderId,
                        Amount = amount,
                        Status = "PENDING",
                        CreatedAt = DateTime.UtcNow
                    };
                    dbContext.PaymentTransactions.Add(transaction);
                }

                // Проверяем баланс и списываем деньги атомарно
                var accountEntity = await dbContext.Accounts
                    .FirstOrDefaultAsync(a => a.Id == transaction.AccountId);

                if (accountEntity == null)
                {
                    transaction.Status = "FAILED";
                    transaction.FailureReason = "Account not found";
                    transaction.ProcessedAt = DateTime.UtcNow;
                    await dbContext.SaveChangesAsync();
                    await CreatePaymentStatusEvent(dbContext, orderId, "FAILED", "Account not found");
                    inboxMessage.IsProcessed = true;
                    inboxMessage.ProcessedAt = DateTime.UtcNow;
                    await dbContext.SaveChangesAsync();
                    return;
                }

                if (accountEntity.Balance < amount)
                {
                    transaction.Status = "FAILED";
                    transaction.FailureReason = "Insufficient funds";
                    transaction.ProcessedAt = DateTime.UtcNow;
                    await dbContext.SaveChangesAsync();
                    await CreatePaymentStatusEvent(dbContext, orderId, "FAILED", "Insufficient funds");
                    inboxMessage.IsProcessed = true;
                    inboxMessage.ProcessedAt = DateTime.UtcNow;
                    await dbContext.SaveChangesAsync();
                    return;
                }

                // Атомарное списание денег (Compare and Swap)
                accountEntity.Balance -= amount;
                accountEntity.UpdatedAt = DateTime.UtcNow;
                transaction.Status = "SUCCESS";
                transaction.ProcessedAt = DateTime.UtcNow;

                await dbContext.SaveChangesAsync();

                // Transactional Outbox - часть 1: создаем задачу на отправку события
                await CreatePaymentStatusEvent(dbContext, orderId, "SUCCESS", null);

                inboxMessage.IsProcessed = true;
                inboxMessage.ProcessedAt = DateTime.UtcNow;
                await dbContext.SaveChangesAsync();

                _logger.LogInformation("Payment processed successfully for order {OrderId}", orderId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing inbox message {MessageId}", inboxMessage.MessageId);
            throw;
        }
    }

    private async Task CreatePaymentStatusEvent(PaymentsDbContext dbContext, Guid orderId, string status, string? failureReason)
    {
        var outboxMessage = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            MessageType = "PaymentStatus",
            Payload = JsonConvert.SerializeObject(new
            {
                OrderId = orderId,
                Status = status,
                FailureReason = failureReason,
                Timestamp = DateTime.UtcNow
            }),
            CreatedAt = DateTime.UtcNow,
            IsSent = false
        };

        dbContext.OutboxMessages.Add(outboxMessage);
        await dbContext.SaveChangesAsync();
    }

    public void StopConsuming()
    {
        _channel?.Close();
        _connection?.Close();
    }

    public void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
    }
}

