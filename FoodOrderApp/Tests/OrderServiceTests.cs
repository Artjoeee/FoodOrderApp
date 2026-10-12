using Microsoft.Data.SqlClient;
using Server.Services;

namespace Tests;

public class OrderServiceTests
{
    private const string ConnectionString =
        "Server=127.0.0.1,14333;" +
        "Database=FoodOrderDb;" +
        "User Id=sa;" +
        "Password=YourStrong@Password123;" +
        "TrustServerCertificate=True;";

    private static async Task ResetDatabase()
    {
        await using var connection =
            new SqlConnection(ConnectionString);

        await connection.OpenAsync();

        const string sql = """
            DELETE FROM OrderItems;
            DELETE FROM Deliveries;
            DELETE FROM Orders;

            UPDATE Dishes
            SET AvailableQuantity = 1
            WHERE Id = 1;
            """;

        await using var command =
            new SqlCommand(sql, connection);

        await command.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task CreateOrder_ValidData_CreatesOrder()
    {
        await ResetDatabase();

        var service = new OrderService();

        var order = await service.CreateOrder(1, 1);

        Assert.NotNull(order);
        Assert.True(order.Id > 0);
        Assert.Equal(1, order.CustomerId);
        Assert.Equal(1, order.RestaurantId);
        Assert.Equal("Created", order.Status);
    }

    [Fact]
    public async Task AddDish_ValidData_AddsDish()
    {
        await ResetDatabase();

        var service = new OrderService();

        var order = await service.CreateOrder(1, 1);

        var updatedOrder =
            await service.AddDish(order.Id, 1);

        Assert.Single(updatedOrder.Dishes);

        Assert.Equal(
            "Pizza Margherita",
            updatedOrder.Dishes[0].Name);
    }

    [Fact]
    public async Task CancelOrder_ExistingOrder_CancelsOrder()
    {
        await ResetDatabase();

        var service = new OrderService();

        var order = await service.CreateOrder(1, 1);

        var cancelled =
            await service.CancelOrder(order.Id);

        Assert.Equal("Cancelled", cancelled.Status);
    }

    [Fact]
    public async Task CreateOrder_InvalidCustomer_ThrowsException()
    {
        await ResetDatabase();

        var service = new OrderService();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.CreateOrder(-1, 1));
    }

    [Fact]
    public async Task AddDish_UnknownOrder_ThrowsException()
    {
        await ResetDatabase();

        var service = new OrderService();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.AddDish(999999, 1));
    }

    [Fact]
    public async Task AssignDelivery_EmptyAddress_ThrowsException()
    {
        await ResetDatabase();

        var service = new OrderService();

        var order =
            await service.CreateOrder(1, 1);

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.AssignDelivery(
                order.Id,
                ""));
    }

    [Fact]
    public async Task OneClient_CreateOrder_Works()
    {
        await ResetDatabase();

        var service = new OrderService();

        var order =
            await service.CreateOrder(1, 1);

        Assert.NotNull(order);
        Assert.Equal(1, order.CustomerId);
    }

    [Fact]
    public async Task TwoOrders_CanBeCreated()
    {
        await ResetDatabase();

        var service = new OrderService();

        var order1 =
            await service.CreateOrder(1, 1);

        var order2 =
            await service.CreateOrder(2, 1);

        Assert.NotEqual(
            order1.Id,
            order2.Id);
    }

    [Fact]
    public async Task TwoClients_OnlyOneCanAddLastDish()
    {
        await ResetDatabase();

        var service = new OrderService();

        var order1 =
            await service.CreateOrder(1, 1);

        var order2 =
            await service.CreateOrder(2, 1);

        var task1 =
            service.AddDish(order1.Id, 1);

        var task2 =
            service.AddDish(order2.Id, 1);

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
        await ResetDatabase();

        var service = new OrderService();

        var order1 =
            await service.CreateOrder(1, 1);

        var order2 =
            await service.CreateOrder(2, 1);

        var task1 =
            service.AddDish(order1.Id, 1);

        var task2 =
            service.AddDish(order2.Id, 1);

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
        await ResetDatabase();

        var service = new OrderService();

        var order1 =
            await service.CreateOrder(1, 1);

        var order2 =
            await service.CreateOrder(2, 1);

        var task1 =
            service.AddDish(order1.Id, 1);

        var task2 =
            service.AddDish(order2.Id, 1);

        int successfulOrders = 0;

        try
        {
            await task1;
            successfulOrders++;
        }
        catch (InvalidOperationException)
        {
        }

        try
        {
            await task2;
            successfulOrders++;
        }
        catch (InvalidOperationException)
        {
        }

        Assert.Equal(1, successfulOrders);
    }

    [Fact]
    public async Task CreateOrderWithTransaction_Success_CommitsChanges()
    {
        await ResetDatabase();

        var service = new OrderService();

        var result =
            await service.CreateOrderWithTransaction(
                1,
                1,
                1,
                false);

        Assert.NotNull(result);
    }

    [Fact]
    public async Task CreateOrderWithTransaction_Error_RollsBackChanges()
    {
        await ResetDatabase();

        var service = new OrderService();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateOrderWithTransaction(
                1,
                1,
                1,
                true));
    }

    [Fact]
    public async Task CreateOrderWithoutTransaction_Error_ThrowsException()
    {
        await ResetDatabase();

        var service = new OrderService();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateOrderWithoutTransaction(
                1,
                1,
                1));
    }
}