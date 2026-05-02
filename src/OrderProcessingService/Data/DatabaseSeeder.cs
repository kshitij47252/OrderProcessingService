using OrderProcessingService.Repositories;

namespace OrderProcessingService.Data;

public class DatabaseSeeder
{
    private readonly IProductRepository _productRepository;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(IProductRepository productRepository, ILogger<DatabaseSeeder> logger)
    {
        _productRepository = productRepository;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        _logger.LogInformation("Seeding database with initial products...");
        await _productRepository.SeedProductsAsync();
        _logger.LogInformation("Database seeding complete.");
    }
}
