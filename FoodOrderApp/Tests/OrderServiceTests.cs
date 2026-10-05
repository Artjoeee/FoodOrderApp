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
    public async Task AddDish_ValidData_AddsDish()
    {
        var service = new OrderService();

        var order = service.CreateOrder(1, 1);

        var updatedOrder = await service.AddDish(order.Id, 1);

        Assert.Single(updatedOrder.Dishes);
        Assert.Equal(
            "Pizza Margherita",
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
    public async Task AddDish_UnknownOrder_ThrowsException()
    {
        var service = new OrderService();

        await Assert.ThrowsAsync<KeyNotFoundException>(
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

    [Fact]
    public async Task OneClient_CreateOrder_Works()
    {
        var service = new OrderService();

        var order = service.CreateOrder(1, 1);

        Assert.NotNull(order);
        Assert.Equal(1, order.CustomerId);
    }

    [Fact]
    public async Task TwoOrders_CanBeCreated()
    {
        var service = new OrderService();

        var order1 = service.CreateOrder(1, 1);
        var order2 = service.CreateOrder(2, 1);

        Assert.NotEqual(order1.Id, order2.Id);
    }

    [Fact]
    public async Task TwoClients_OnlyOneCanAddLastDish()
    {
        var service = new OrderService();

        var order1 = service.CreateOrder(1, 1);
        var order2 = service.CreateOrder(2, 1);

        var task1 = service.AddDish(order1.Id, 1);
        var task2 = service.AddDish(order2.Id, 1);

        int successCount = 0;
        int failCount = 0;

        try
        {
            await task1;
            successCount++;
        }
        catch (InvalidOperationException)
        {
            failCount++;
        }

        try
        {
            await task2;
            successCount++;
        }
        catch (InvalidOperationException)
        {
            failCount++;
        }

        Assert.Equal(1, successCount);
        Assert.Equal(1, failCount);
    }

    [Fact]
    public async Task AddDish_ConcurrentRequests_OnlyOneSucceeds()
    {
        var service = new OrderService();

        var order1 = service.CreateOrder(1, 1);
        var order2 = service.CreateOrder(2, 1);

        var task1 = service.AddDish(order1.Id, 1);
        var task2 = service.AddDish(order2.Id, 1);

        int successCount = 0;
        int failCount = 0;

        try
        {
            await task1;
            successCount++;
        }
        catch (InvalidOperationException)
        {
            failCount++;
        }

        try
        {
            await task2;
            successCount++;
        }
        catch (InvalidOperationException)
        {
            failCount++;
        }

        Assert.Equal(1, successCount);
        Assert.Equal(1, failCount);
    }

    [Fact]
    public async Task AddDish_ConcurrentRequests_QuantityDoesNotBecomeNegative()
    {
        var service = new OrderService();

        var order1 = service.CreateOrder(1, 1);
        var order2 = service.CreateOrder(2, 1);

        var task1 = service.AddDish(order1.Id, 1);
        var task2 = service.AddDish(order2.Id, 1);

        await Task.WhenAll(
            task1.ContinueWith(_ => { }),
            task2.ContinueWith(_ => { }));

        int successfulOrders = 0;

        if (task1.Status == TaskStatus.RanToCompletion)
            successfulOrders++;

        if (task2.Status == TaskStatus.RanToCompletion)
            successfulOrders++;

        Assert.Equal(1, successfulOrders);
    }
}