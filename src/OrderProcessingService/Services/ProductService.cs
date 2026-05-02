using OrderProcessingService.Models;
using OrderProcessingService.Repositories;

namespace OrderProcessingService.Services;

public class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;
    private readonly ICacheService _cacheService;
    private const string AllProductsCacheKey = "products:all";
    private const string ProductCacheKeyPrefix = "products:";

    public ProductService(IProductRepository productRepository, ICacheService cacheService)
    {
        _productRepository = productRepository;
        _cacheService = cacheService;
    }

    public async Task<List<Product>> GetAllAsync()
    {
        var cached = await _cacheService.GetAsync<List<Product>>(AllProductsCacheKey);
        if (cached != null) return cached;

        var products = await _productRepository.GetAllAsync();
        await _cacheService.SetAsync(AllProductsCacheKey, products, TimeSpan.FromMinutes(2));
        return products;
    }

    public async Task<Product?> GetByIdAsync(string id)
    {
        var cacheKey = $"{ProductCacheKeyPrefix}{id}";
        var cached = await _cacheService.GetAsync<Product>(cacheKey);
        if (cached != null) return cached;

        var product = await _productRepository.GetByIdAsync(id);
        if (product != null)
        {
            await _cacheService.SetAsync(cacheKey, product, TimeSpan.FromMinutes(5));
        }
        return product;
    }
}
