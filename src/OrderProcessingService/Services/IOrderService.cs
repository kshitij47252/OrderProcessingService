using OrderProcessingService.Models;

namespace OrderProcessingService.Services;

public interface IOrderService
{
    Task<Order> CreateOrderAsync(CreateOrderRequest request);
    Task<Order?> GetByIdAsync(string id);
    Task<Order> UpdateStatusAsync(string id, string newStatus);
}
