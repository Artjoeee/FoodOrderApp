using Server.Services;

namespace Tests;

public class OrderServiceTests
{
    [Fact]
    public void CreateOrder_ValidData_CreatesOrder()
    {
        var service = new OrderService();

        var order = service.CreateOrder(1, 1);

        Assert.NotNull(order);
        Assert.Equal(1, order.Id);
        Assert.Equal(1, order.CustomerId);
        Assert.Equal("Created", order.Status);
    }

    [Fact]
    public void AddDish_ValidData_AddsDish()
    {
        var service = new OrderService();

        var order = service.CreateOrder(1, 1);

        var updatedOrder = service.AddDish(order.Id, 1);

        Assert.Single(updatedOrder.Dishes);
        Assert.Equal("Pizza Margherita",
            updatedOrder.Dishes[0].Name);
    }

    [Fact]
    public void CancelOrder_ExistingOrder_CancelsOrder()
    {
        var service = new OrderService();

        var order = service.CreateOrder(1, 1);

        var cancelled = service.CancelOrder(order.Id);

        Assert.Equal("Cancelled", cancelled.Status);
    }

    [Fact]
    public void CreateOrder_InvalidCustomer_ThrowsException()
    {
        var service = new OrderService();

        Assert.Throws<ArgumentException>(
            () => service.CreateOrder(-1, 1));
    }

    [Fact]
    public void AddDish_UnknownOrder_ThrowsException()
    {
        var service = new OrderService();

        Assert.Throws<KeyNotFoundException>(
            () => service.AddDish(999, 1));
    }

    [Fact]
    public void AssignDelivery_EmptyAddress_ThrowsException()
    {
        var service = new OrderService();

        var order = service.CreateOrder(1, 1);

        Assert.Throws<ArgumentException>(
            () => service.AssignDelivery(order.Id, ""));
    }
}