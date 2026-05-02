using OrderProcessingService.Models;

namespace OrderProcessingService.Repositories;

public interface IProductRepository
{
    Task<List<Product>> GetAllAsync();
    Task<Product?> GetByIdAsync(string id);
    Task<bool> ReserveStockAsync(string productId, int quantity);
    Task RestoreStockAsync(string productId, int quantity);
    Task SeedProductsAsync();
}
