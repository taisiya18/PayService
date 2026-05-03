namespace OrdersService.Services;

public interface IOrderHubService
{
    Task NotifyOrderStatusChangedAsync(Guid orderId, string status);
}

