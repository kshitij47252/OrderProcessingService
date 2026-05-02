using OrderProcessingService.Models;

namespace OrderProcessingService.Repositories;

public interface IOrderRepository
{
    Task<Order> CreateAsync(Order order);
    Task<Order?> GetByIdAsync(string id);
    Task<Order?> UpdateStatusAsync(string id, OrderStatus newStatus);
}
