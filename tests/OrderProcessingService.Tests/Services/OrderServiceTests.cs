using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using OrderProcessingService.Events;
using OrderProcessingService.Models;
using OrderProcessingService.Repositories;
using OrderProcessingService.Services;
using Xunit;

namespace OrderProcessingService.Tests.Services;

public class OrderServiceTests
{
    private readonly Mock<IOrderRepository> _orderRepositoryMock;
    private readonly Mock<IProductRepository> _productRepositoryMock;
    private readonly Mock<IMessageBroker> _messageBrokerMock;
    private readonly Mock<ICacheService> _cacheServiceMock;
    private readonly Mock<ILogger<OrderService>> _loggerMock;
    private readonly OrderService _orderService;

    public OrderServiceTests()
    {
        _orderRepositoryMock = new Mock<IOrderRepository>();
        _productRepositoryMock = new Mock<IProductRepository>();
        _messageBrokerMock = new Mock<IMessageBroker>();
        _cacheServiceMock = new Mock<ICacheService>();
        _loggerMock = new Mock<ILogger<OrderService>>();

        _orderService = new OrderService(
            _orderRepositoryMock.Object,
            _productRepositoryMock.Object,
            _messageBrokerMock.Object,
            _cacheServiceMock.Object,
            _loggerMock.Object
        );
    }

    [Fact]
    public async Task CreateOrderAsync_WithValidRequest_CreatesOrderAndPublishesEvent()
    {
        // Arrange
        var product = new Product { Id = "prod1", Name = "Test Product", Price = 25.00m, StockQuantity = 10 };
        var request = new CreateOrderRequest
        {
            Items = new List<OrderItemRequest> { new() { ProductId = "prod1", Quantity = 2 } },
            CustomerEmail = "test@example.com",
            ShippingAddress = "123 Test St"
        };

        _productRepositoryMock.Setup(r => r.GetByIdAsync("prod1")).ReturnsAsync(product);
        _productRepositoryMock.Setup(r => r.ReserveStockAsync("prod1", 2)).ReturnsAsync(true);
        _orderRepositoryMock.Setup(r => r.CreateAsync(It.IsAny<Order>()))
            .ReturnsAsync((Order o) => { o.Id = "order1"; return o; });
        _messageBrokerMock.Setup(m => m.PublishAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<OrderCreatedEvent>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _orderService.CreateOrderAsync(request);

        // Assert
        result.Should().NotBeNull();
        result.TotalAmount.Should().Be(50.00m);
        result.Status.Should().Be(OrderStatus.Pending);
        result.Items.Should().HaveCount(1);

        _messageBrokerMock.Verify(
            m => m.PublishAsync("order_events", "order.created", It.IsAny<OrderCreatedEvent>()),
            Times.Once);
        _cacheServiceMock.Verify(c => c.RemoveAsync("products:all"), Times.Once);
    }

    [Fact]
    public async Task CreateOrderAsync_WithEmptyItems_ThrowsArgumentException()
    {
        // Arrange
        var request = new CreateOrderRequest
        {
            Items = new List<OrderItemRequest>(),
            CustomerEmail = "test@example.com",
            ShippingAddress = "123 Test St"
        };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _orderService.CreateOrderAsync(request));
    }

    [Fact]
    public async Task CreateOrderAsync_WithMissingEmail_ThrowsArgumentException()
    {
        // Arrange
        var request = new CreateOrderRequest
        {
            Items = new List<OrderItemRequest> { new() { ProductId = "prod1", Quantity = 1 } },
            CustomerEmail = "",
            ShippingAddress = "123 Test St"
        };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _orderService.CreateOrderAsync(request));
    }

    [Fact]
    public async Task CreateOrderAsync_WithInsufficientStock_ThrowsInvalidOperationException()
    {
        // Arrange
        var product = new Product { Id = "prod1", Name = "Test Product", Price = 25.00m, StockQuantity = 1 };
        var request = new CreateOrderRequest
        {
            Items = new List<OrderItemRequest> { new() { ProductId = "prod1", Quantity = 5 } },
            CustomerEmail = "test@example.com",
            ShippingAddress = "123 Test St"
        };

        _productRepositoryMock.Setup(r => r.GetByIdAsync("prod1")).ReturnsAsync(product);
        _productRepositoryMock.Setup(r => r.ReserveStockAsync("prod1", 5)).ReturnsAsync(false);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => _orderService.CreateOrderAsync(request));
    }

    [Fact]
    public async Task CreateOrderAsync_WithNonExistentProduct_ThrowsKeyNotFoundException()
    {
        // Arrange
        var request = new CreateOrderRequest
        {
            Items = new List<OrderItemRequest> { new() { ProductId = "nonexistent", Quantity = 1 } },
            CustomerEmail = "test@example.com",
            ShippingAddress = "123 Test St"
        };

        _productRepositoryMock.Setup(r => r.GetByIdAsync("nonexistent")).ReturnsAsync((Product?)null);

        // Act & Assert
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _orderService.CreateOrderAsync(request));
    }

    [Fact]
    public async Task CreateOrderAsync_WhenReservationFails_RollsBackPreviousReservations()
    {
        // Arrange
        var product1 = new Product { Id = "prod1", Name = "Product 1", Price = 10m, StockQuantity = 5 };
        var product2 = new Product { Id = "prod2", Name = "Product 2", Price = 20m, StockQuantity = 0 };

        var request = new CreateOrderRequest
        {
            Items = new List<OrderItemRequest>
            {
                new() { ProductId = "prod1", Quantity = 2 },
                new() { ProductId = "prod2", Quantity = 3 }
            },
            CustomerEmail = "test@example.com",
            ShippingAddress = "123 Test St"
        };

        _productRepositoryMock.Setup(r => r.GetByIdAsync("prod1")).ReturnsAsync(product1);
        _productRepositoryMock.Setup(r => r.GetByIdAsync("prod2")).ReturnsAsync(product2);
        _productRepositoryMock.Setup(r => r.ReserveStockAsync("prod1", 2)).ReturnsAsync(true);
        _productRepositoryMock.Setup(r => r.ReserveStockAsync("prod2", 3)).ReturnsAsync(false);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => _orderService.CreateOrderAsync(request));

        // Verify rollback
        _productRepositoryMock.Verify(r => r.RestoreStockAsync("prod1", 2), Times.Once);
    }
}
