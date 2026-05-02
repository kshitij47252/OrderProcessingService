using FluentAssertions;
using OrderProcessingService.Models;
using OrderProcessingService.Services;
using Xunit;

namespace OrderProcessingService.Tests.Services;

public class StatusTransitionTests
{
    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Confirmed, true)]
    [InlineData(OrderStatus.Pending, OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.Confirmed, OrderStatus.Processing, true)]
    [InlineData(OrderStatus.Confirmed, OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.Processing, OrderStatus.Shipped, true)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Delivered, true)]
    [InlineData(OrderStatus.Pending, OrderStatus.Shipped, false)]
    [InlineData(OrderStatus.Pending, OrderStatus.Delivered, false)]
    [InlineData(OrderStatus.Confirmed, OrderStatus.Delivered, false)]
    [InlineData(OrderStatus.Processing, OrderStatus.Cancelled, false)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Cancelled, false)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Cancelled, false)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Pending, false)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Pending, false)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Confirmed, false)]
    public void IsValidTransition_ReturnsExpectedResult(OrderStatus current, OrderStatus target, bool expected)
    {
        var result = OrderService.IsValidTransition(current, target);
        result.Should().Be(expected);
    }

    [Fact]
    public void TerminalStates_HaveNoValidTransitions()
    {
        // Delivered and Cancelled are terminal states
        OrderService.IsValidTransition(OrderStatus.Delivered, OrderStatus.Pending).Should().BeFalse();
        OrderService.IsValidTransition(OrderStatus.Delivered, OrderStatus.Confirmed).Should().BeFalse();
        OrderService.IsValidTransition(OrderStatus.Delivered, OrderStatus.Processing).Should().BeFalse();
        OrderService.IsValidTransition(OrderStatus.Delivered, OrderStatus.Shipped).Should().BeFalse();
        OrderService.IsValidTransition(OrderStatus.Delivered, OrderStatus.Cancelled).Should().BeFalse();

        OrderService.IsValidTransition(OrderStatus.Cancelled, OrderStatus.Pending).Should().BeFalse();
        OrderService.IsValidTransition(OrderStatus.Cancelled, OrderStatus.Confirmed).Should().BeFalse();
        OrderService.IsValidTransition(OrderStatus.Cancelled, OrderStatus.Processing).Should().BeFalse();
        OrderService.IsValidTransition(OrderStatus.Cancelled, OrderStatus.Shipped).Should().BeFalse();
        OrderService.IsValidTransition(OrderStatus.Cancelled, OrderStatus.Delivered).Should().BeFalse();
    }
}
