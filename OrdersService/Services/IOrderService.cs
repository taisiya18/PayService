using OrdersService.DTOs;

namespace OrdersService.Services;

public interface IOrderService
{
    Task<OrderResponse> CreateOrderAsync(CreateOrderRequest request);
    Task<List<OrderResponse>> GetOrdersByUserIdAsync(Guid userId);
    Task<OrderResponse?> GetOrderByIdAsync(Guid orderId);
    Task UpdateOrderStatusAsync(Guid orderId, string status);
}

