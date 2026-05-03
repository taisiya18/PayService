using System.Linq;
using System.Text;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using OrdersService.Data;
using OrdersService.Hubs;
using OrdersService.Models;
using OrdersService.Services;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace OrdersService.Services;

public class MessageQueueService : IMessageQueueService, IDisposable
{
    private readonly IConnection _connection;
    private readonly IModel _channel;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<MessageQueueService> _logger;
    private readonly IHubContext<OrderHub> _hubContext;
    private readonly string _orderPaymentQueue = "order_payment_queue";
    private readonly string _paymentStatusExchange = "payment_status_exchange";
    private readonly string _paymentStatusQueue = "payment_status_queue";

    public MessageQueueService(
        IConnection connection,
        IServiceProvider serviceProvider,
        ILogger<MessageQueueService> logger,
        IHubContext<OrderHub> hubContext)
    {
        _connection = connection;
        _channel = _connection.CreateModel();
        _serviceProvider = serviceProvider;
        _logger = logger;
        _hubContext = hubContext;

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
        // Потребляем сообщения о статусе оплаты
        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.Received += async (model, ea) =>
        {
            var body = ea.Body.ToArray();
            var message = Encoding.UTF8.GetString(body);
            var messageId = ea.BasicProperties.MessageId ?? Guid.NewGuid().ToString();

            _logger.LogInformation("Received payment status message {MessageId}", messageId);

            using var scope = _serviceProvider.CreateScope();
            var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();

            try
            {
                dynamic? messageData = JsonConvert.DeserializeObject(message);
                if (messageData == null)
                {
                    throw new InvalidOperationException("Failed to deserialize message");
                }

                Guid orderId = messageData.OrderId;
                string? status = messageData.Status?.ToString();
                
                if (string.IsNullOrEmpty(status))
                {
                    _logger.LogWarning("Payment status message has no Status field for order {OrderId}", orderId);
                    _channel.BasicAck(ea.DeliveryTag, false);
                    return;
                }

                // Идемпотентная обработка - обновляем статус заказа
                string orderStatus = status == "SUCCESS" ? "FINISHED" : "CANCELLED";
                if (status == "SUCCESS")
                {
                    await orderService.UpdateOrderStatusAsync(orderId, "FINISHED");
                }
                else if (status == "FAILED")
                {
                    await orderService.UpdateOrderStatusAsync(orderId, "CANCELLED");
                }

                // Получаем обновленную информацию о заказе
                var updatedOrder = await orderService.GetOrderByIdAsync(orderId);
                if (updatedOrder == null)
                {
                    _logger.LogWarning("Order {OrderId} not found after status update", orderId);
                    _channel.BasicAck(ea.DeliveryTag, false);
                    return;
                }

                // Получаем список всех заказов пользователя для обновления на фронтенде
                var userOrders = await orderService.GetOrdersByUserIdAsync(updatedOrder.UserId);

                // Отправляем уведомление через WebSocket с полной информацией
                var notificationData = new
                {
                    OrderId = orderId,
                    Status = status ?? "UNKNOWN", // Гарантируем, что Status всегда есть
                    PaymentStatus = status, // Сохраняем оригинальный статус платежа
                    OrderStatus = updatedOrder.Status, // Статус заказа
                    Order = new
                    {
                        Id = updatedOrder.Id,
                        UserId = updatedOrder.UserId,
                        Amount = updatedOrder.Amount,
                        Description = updatedOrder.Description,
                        Status = updatedOrder.Status,
                        CreatedAt = updatedOrder.CreatedAt,
                        UpdatedAt = updatedOrder.UpdatedAt
                    },
                    AllOrders = userOrders.Select(o => new
                    {
                        Id = o.Id,
                        UserId = o.UserId,
                        Amount = o.Amount,
                        Description = o.Description,
                        Status = o.Status,
                        CreatedAt = o.CreatedAt,
                        UpdatedAt = o.UpdatedAt
                    }).ToArray(),
                    Timestamp = DateTime.UtcNow
                };

                _logger.LogInformation("Sending WebSocket notification for order {OrderId} with status {Status}", orderId, status);
                await _hubContext.Clients.All.SendAsync("OrderStatusChanged", notificationData);

                _channel.BasicAck(ea.DeliveryTag, false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing payment status message {MessageId}", messageId);
                _channel.BasicNack(ea.DeliveryTag, false, true);
            }
        };

        _channel.BasicConsume(queue: _paymentStatusQueue, autoAck: false, consumer: consumer);
        _logger.LogInformation("Started consuming from queue {Queue}", _paymentStatusQueue);
        return Task.CompletedTask;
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

