using Microsoft.AspNetCore.SignalR;
using OrdersService.Hubs;

namespace OrdersService.Services;

public class OrderHubService : IOrderHubService
{
    private readonly IHubContext<OrderHub> _hubContext;
    private readonly ILogger<OrderHubService> _logger;

    public OrderHubService(IHubContext<OrderHub> hubContext, ILogger<OrderHubService> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task NotifyOrderStatusChangedAsync(Guid orderId, string status)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync("OrderStatusChanged", new
            {
                OrderId = orderId,
                Status = status,
                Timestamp = DateTime.UtcNow
            });

            _logger.LogInformation("Sent WebSocket notification for order {OrderId} with status {Status}", orderId, status);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending WebSocket notification for order {OrderId}", orderId);
        }
    }
}

