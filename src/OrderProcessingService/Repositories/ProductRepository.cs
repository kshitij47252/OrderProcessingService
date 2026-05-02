using MongoDB.Driver;
using OrderProcessingService.Models;

namespace OrderProcessingService.Repositories;

public class ProductRepository : IProductRepository
{
    private readonly IMongoCollection<Product> _products;

    public ProductRepository(IMongoDatabase database)
    {
        _products = database.GetCollection<Product>("products");
    }

    public async Task<List<Product>> GetAllAsync()
    {
        return await _products.Find(_ => true).ToListAsync();
    }

    public async Task<Product?> GetByIdAsync(string id)
    {
        return await _products.Find(p => p.Id == id).FirstOrDefaultAsync();
    }

    /// <summary>
    /// Atomically reserves stock using FindOneAndUpdate with a filter condition.
    /// This prevents race conditions — only succeeds if sufficient stock exists.
    /// </summary>
    public async Task<bool> ReserveStockAsync(string productId, int quantity)
    {
        var filter = Builders<Product>.Filter.And(
            Builders<Product>.Filter.Eq(p => p.Id, productId),
            Builders<Product>.Filter.Gte(p => p.StockQuantity, quantity)
        );

        var update = Builders<Product>.Update.Inc(p => p.StockQuantity, -quantity);

        var result = await _products.FindOneAndUpdateAsync(
            filter,
            update,
            new FindOneAndUpdateOptions<Product> { ReturnDocument = ReturnDocument.After }
        );

        return result != null;
    }

    public async Task RestoreStockAsync(string productId, int quantity)
    {
        var filter = Builders<Product>.Filter.Eq(p => p.Id, productId);
        var update = Builders<Product>.Update.Inc(p => p.StockQuantity, quantity);
        await _products.UpdateOneAsync(filter, update);
    }

    public async Task SeedProductsAsync()
    {
        var count = await _products.CountDocumentsAsync(_ => true);
        if (count > 0) return;

        var products = new List<Product>
        {
            new() { Name = "Wireless Headphones", Description = "Bluetooth over-ear headphones with noise cancellation", Price = 79.99m, StockQuantity = 100, Sku = "WH-001" },
            new() { Name = "Mechanical Keyboard", Description = "RGB mechanical keyboard with Cherry MX switches", Price = 129.99m, StockQuantity = 50, Sku = "MK-002" },
            new() { Name = "USB-C Hub", Description = "7-in-1 USB-C hub with HDMI and ethernet", Price = 49.99m, StockQuantity = 200, Sku = "UH-003" },
            new() { Name = "Laptop Stand", Description = "Adjustable aluminum laptop stand", Price = 39.99m, StockQuantity = 150, Sku = "LS-004" },
            new() { Name = "Webcam 4K", Description = "4K webcam with autofocus and built-in microphone", Price = 89.99m, StockQuantity = 75, Sku = "WC-005" }
        };

        await _products.InsertManyAsync(products);
    }
}
