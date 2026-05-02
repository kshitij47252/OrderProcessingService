using FluentAssertions;
using Moq;
using OrderProcessingService.Models;
using OrderProcessingService.Repositories;
using OrderProcessingService.Services;
using Xunit;

namespace OrderProcessingService.Tests.Services;

public class ProductServiceTests
{
    private readonly Mock<IProductRepository> _productRepositoryMock;
    private readonly Mock<ICacheService> _cacheServiceMock;
    private readonly ProductService _productService;

    public ProductServiceTests()
    {
        _productRepositoryMock = new Mock<IProductRepository>();
        _cacheServiceMock = new Mock<ICacheService>();
        _productService = new ProductService(_productRepositoryMock.Object, _cacheServiceMock.Object);
    }

    [Fact]
    public async Task GetAllAsync_WhenCacheHit_ReturnsCachedProducts()
    {
        // Arrange
        var cachedProducts = new List<Product>
        {
            new() { Id = "1", Name = "Cached Product", Price = 10m, StockQuantity = 5 }
        };
        _cacheServiceMock.Setup(c => c.GetAsync<List<Product>>("products:all"))
            .ReturnsAsync(cachedProducts);

        // Act
        var result = await _productService.GetAllAsync();

        // Assert
        result.Should().BeEquivalentTo(cachedProducts);
        _productRepositoryMock.Verify(r => r.GetAllAsync(), Times.Never);
    }

    [Fact]
    public async Task GetAllAsync_WhenCacheMiss_FetchesFromRepositoryAndCaches()
    {
        // Arrange
        var products = new List<Product>
        {
            new() { Id = "1", Name = "Product 1", Price = 10m, StockQuantity = 5 }
        };
        _cacheServiceMock.Setup(c => c.GetAsync<List<Product>>("products:all"))
            .ReturnsAsync((List<Product>?)null);
        _productRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(products);

        // Act
        var result = await _productService.GetAllAsync();

        // Assert
        result.Should().BeEquivalentTo(products);
        _cacheServiceMock.Verify(
            c => c.SetAsync("products:all", products, It.IsAny<TimeSpan?>()),
            Times.Once);
    }

    [Fact]
    public async Task GetByIdAsync_WhenProductNotFound_ReturnsNull()
    {
        // Arrange
        _cacheServiceMock.Setup(c => c.GetAsync<Product>("products:nonexistent"))
            .ReturnsAsync((Product?)null);
        _productRepositoryMock.Setup(r => r.GetByIdAsync("nonexistent"))
            .ReturnsAsync((Product?)null);

        // Act
        var result = await _productService.GetByIdAsync("nonexistent");

        // Assert
        result.Should().BeNull();
        _cacheServiceMock.Verify(
            c => c.SetAsync(It.IsAny<string>(), It.IsAny<Product>(), It.IsAny<TimeSpan?>()),
            Times.Never);
    }
}
