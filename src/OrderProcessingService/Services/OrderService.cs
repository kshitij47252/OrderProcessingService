using OrderProcessingService.Events;
using OrderProcessingService.Models;
using OrderProcessingService.Repositories;

namespace OrderProcessingService.Services;

public class OrderService : IOrderService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IProductRepository _productRepository;
    private readonly IMessageBroker _messageBroker;
    private readonly ICacheService _cacheService;
    private readonly ILogger<OrderService> _logger;

    // Valid status transitions
    private static readonly Dictionary<OrderStatus, HashSet<OrderStatus>> ValidTransitions = new()
    {
        { OrderStatus.Pending, new HashSet<OrderStatus> { OrderStatus.Confirmed, OrderStatus.Cancelled } },
        { OrderStatus.Confirmed, new HashSet<OrderStatus> { OrderStatus.Processing, OrderStatus.Cancelled } },
        { OrderStatus.Processing, new HashSet<OrderStatus> { OrderStatus.Shipped } },
        { OrderStatus.Shipped, new HashSet<OrderStatus> { OrderStatus.Delivered } },
        { OrderStatus.Delivered, new HashSet<OrderStatus>() },
        { OrderStatus.Cancelled, new HashSet<OrderStatus>() }
    };

    public OrderService(
        IOrderRepository orderRepository,
        IProductRepository productRepository,
        IMessageBroker messageBroker,
        ICacheService cacheService,
        ILogger<OrderService> logger)
    {
        _orderRepository = orderRepository;
        _productRepository = productRepository;
        _messageBroker = messageBroker;
        _cacheService = cacheService;
        _logger = logger;
    }

    public async Task<Order> CreateOrderAsync(CreateOrderRequest request)
    {
        if (request.Items == null || request.Items.Count == 0)
            throw new ArgumentException("Order must contain at least one item.");

        if (string.IsNullOrWhiteSpace(request.CustomerEmail))
            throw new ArgumentException("Customer email is required.");

        if (string.IsNullOrWhiteSpace(request.ShippingAddress))
            throw new ArgumentException("Shipping address is required.");

        var orderItems = new List<OrderItem>();
        var reservedProducts = new List<(string ProductId, int Quantity)>();

        try
        {
            foreach (var item in request.Items)
            {
                if (item.Quantity <= 0)
                    throw new ArgumentException($"Quantity must be greater than zero for product {item.ProductId}.");

                var product = await _productRepository.GetByIdAsync(item.ProductId);
                if (product == null)
                    throw new KeyNotFoundException($"Product with ID '{item.ProductId}' not found.");

                // Atomic stock reservation — prevents race conditions
                var reserved = await _productRepository.ReserveStockAsync(item.ProductId, item.Quantity);
                if (!reserved)
                    throw new InvalidOperationException($"Insufficient stock for product '{product.Name}'. Available: {product.StockQuantity}, Requested: {item.Quantity}");

                reservedProducts.Add((item.ProductId, item.Quantity));

                orderItems.Add(new OrderItem
                {
                    ProductId = item.ProductId,
                    ProductName = product.Name,
                    Quantity = item.Quantity,
                    UnitPrice = product.Price
                });
            }

            var order = new Order
            {
                Items = orderItems,
                Status = OrderStatus.Pending,
                TotalAmount = orderItems.Sum(i => i.UnitPrice * i.Quantity),
                CustomerEmail = request.CustomerEmail,
                ShippingAddress = request.ShippingAddress,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            var createdOrder = await _orderRepository.CreateAsync(order);

            // Invalidate product cache since stock changed
            await InvalidateProductCacheAsync();

            // Publish order created event
            var orderEvent = new OrderCreatedEvent
            {
                OrderId = createdOrder.Id,
                CustomerEmail = createdOrder.CustomerEmail,
                ShippingAddress = createdOrder.ShippingAddress,
                TotalAmount = createdOrder.TotalAmount,
                CreatedAt = createdOrder.CreatedAt,
                Items = createdOrder.Items.Select(i => new OrderItemEvent
                {
                    ProductId = i.ProductId,
                    ProductName = i.ProductName,
                    Quantity = i.Quantity,
                    UnitPrice = i.UnitPrice
                }).ToList()
            };

            await _messageBroker.PublishAsync("order_events", "order.created", orderEvent);
            _logger.LogInformation("Order {OrderId} created successfully", createdOrder.Id);

            return createdOrder;
        }
        catch
        {
            // Rollback stock reservations on failure
            foreach (var (productId, quantity) in reservedProducts)
            {
                await _productRepository.RestoreStockAsync(productId, quantity);
            }
            throw;
        }
    }

    public async Task<Order?> GetByIdAsync(string id)
    {
        return await _orderRepository.GetByIdAsync(id);
    }

    public async Task<Order> UpdateStatusAsync(string id, string newStatus)
    {
        if (!Enum.TryParse<OrderStatus>(newStatus, ignoreCase: true, out var targetStatus))
            throw new ArgumentException($"Invalid status: '{newStatus}'. Valid statuses are: {string.Join(", ", Enum.GetNames<OrderStatus>())}");

        var order = await _orderRepository.GetByIdAsync(id);
        if (order == null)
            throw new KeyNotFoundException($"Order with ID '{id}' not found.");

        if (!IsValidTransition(order.Status, targetStatus))
            throw new InvalidOperationException(
                $"Cannot transition from '{order.Status}' to '{targetStatus}'. " +
                $"Valid transitions from '{order.Status}': {string.Join(", ", ValidTransitions[order.Status])}");

        // If cancelling, restore reserved stock
        if (targetStatus == OrderStatus.Cancelled)
        {
            foreach (var item in order.Items)
            {
                await _productRepository.RestoreStockAsync(item.ProductId, item.Quantity);
            }
            await InvalidateProductCacheAsync();
        }

        var updatedOrder = await _orderRepository.UpdateStatusAsync(id, targetStatus);
        return updatedOrder!;
    }

    public static bool IsValidTransition(OrderStatus current, OrderStatus target)
    {
        return ValidTransitions.ContainsKey(current) && ValidTransitions[current].Contains(target);
    }

    private async Task InvalidateProductCacheAsync()
    {
        await _cacheService.RemoveAsync("products:all");
    }
}
