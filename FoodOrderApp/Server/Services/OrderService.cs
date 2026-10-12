using Microsoft.Data.SqlClient;
using Server.Models;

namespace Server.Services;

public class OrderService
{
    private const string ConnectionString =
        "Server=127.0.0.1,14333;" +
        "Database=FoodOrderDb;" +
        "User Id=sa;" +
        "Password=YourStrong@Password123;" +
        "TrustServerCertificate=True;";

    private readonly object _syncObject = new();

    public async Task<Order> CreateOrder(
        int customerId,
        int restaurantId)
    {
        if (customerId <= 0)
            throw new ArgumentException(
                "Некорректный ID клиента.");

        if (restaurantId <= 0)
            throw new ArgumentException(
                "Некорректный ID ресторана.");

        await using var connection =
            new SqlConnection(ConnectionString);

        await connection.OpenAsync();

        const string sql = """
            INSERT INTO Orders
                (CustomerId, RestaurantId, Status)
            OUTPUT INSERTED.Id
            VALUES
                (@CustomerId, @RestaurantId, N'Created');
            """;

        await using var command =
            new SqlCommand(sql, connection);

        command.Parameters.AddWithValue(
            "@CustomerId",
            customerId);

        command.Parameters.AddWithValue(
            "@RestaurantId",
            restaurantId);

        int orderId =
            Convert.ToInt32(
                await command.ExecuteScalarAsync());

        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss.fff}] " +
            $"Order {orderId} created in database.");

        return new Order
        {
            Id = orderId,
            CustomerId = customerId,
            RestaurantId = restaurantId,
            Status = "Created"
        };
    }

    public async Task<Order> AddDish(
        int orderId,
        int dishId)
    {
        await using var connection =
            new SqlConnection(ConnectionString);

        await connection.OpenAsync();

        Order order;

        const string orderSql = """
            SELECT Id, CustomerId, RestaurantId, Status
            FROM Orders
            WHERE Id = @OrderId;
            """;

        await using (
            var orderCommand =
                new SqlCommand(orderSql, connection))
        {
            orderCommand.Parameters.AddWithValue(
                "@OrderId",
                orderId);

            await using var reader =
                await orderCommand.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                throw new KeyNotFoundException(
                    "Заказ не найден.");

            order = new Order
            {
                Id = reader.GetInt32(0),
                CustomerId = reader.GetInt32(1),
                RestaurantId = reader.GetInt32(2),
                Status = reader.GetString(3)
            };
        }

        if (order.Status == "Cancelled")
            throw new InvalidOperationException(
                "Нельзя добавить блюдо в отмененный заказ.");

        Dish dish;

        const string dishSql = """
            SELECT
                Id,
                Name,
                Price,
                RestaurantId,
                AvailableQuantity
            FROM Dishes
            WHERE Id = @DishId;
            """;

        await using (
            var dishCommand =
                new SqlCommand(dishSql, connection))
        {
            dishCommand.Parameters.AddWithValue(
                "@DishId",
                dishId);

            await using var reader =
                await dishCommand.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                throw new KeyNotFoundException(
                    "Блюдо не найдено.");

            dish = new Dish
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Price = reader.GetDecimal(2),
                RestaurantId = reader.GetInt32(3),
                AvailableQuantity = reader.GetInt32(4)
            };
        }

        if (dish.RestaurantId != order.RestaurantId)
            throw new InvalidOperationException(
                "Блюдо принадлежит другому ресторану.");

        await Task.Delay(5000);

        lock (_syncObject)
        {
            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss.fff}] " +
                $"Order {orderId} → LOCK");

            try
            {
                Console.WriteLine(
                    $"[{DateTime.Now:HH:mm:ss.fff}] " +
                    $"Order {orderId} → " +
                    $"Available = {dish.AvailableQuantity}");

                if (dish.AvailableQuantity <= 0)
                {
                    Console.WriteLine(
                        $"[{DateTime.Now:HH:mm:ss.fff}] " +
                        $"Order {orderId} → FAIL");

                    throw new InvalidOperationException(
                        "Блюдо закончилось.");
                }

                const string updateSql = """
                    UPDATE Dishes
                    SET AvailableQuantity =
                        AvailableQuantity - 1
                    WHERE Id = @DishId
                      AND AvailableQuantity > 0;
                    """;

                using (
                    var updateCommand =
                        new SqlCommand(
                            updateSql,
                            connection))
                {
                    updateCommand.Parameters.AddWithValue(
                        "@DishId",
                        dishId);

                    int affectedRows =
                        updateCommand.ExecuteNonQuery();

                    if (affectedRows != 1)
                    {
                        throw new InvalidOperationException(
                            "Блюдо закончилось.");
                    }
                }

                const string itemSql = """
                    INSERT INTO OrderItems
                        (OrderId, DishId, Price)
                    VALUES
                        (@OrderId, @DishId, @Price);
                    """;

                using (
                    var itemCommand =
                        new SqlCommand(
                            itemSql,
                            connection))
                {
                    itemCommand.Parameters.AddWithValue(
                        "@OrderId",
                        orderId);

                    itemCommand.Parameters.AddWithValue(
                        "@DishId",
                        dishId);

                    itemCommand.Parameters.AddWithValue(
                        "@Price",
                        dish.Price);

                    itemCommand.ExecuteNonQuery();
                }

                dish.AvailableQuantity--;

                order.Dishes.Add(dish);

                Console.WriteLine(
                    $"[{DateTime.Now:HH:mm:ss.fff}] " +
                    $"Order {orderId} → SUCCESS");

                Console.WriteLine(
                    $"[{DateTime.Now:HH:mm:ss.fff}] " +
                    $"Order {orderId} → " +
                    $"Remaining = " +
                    $"{dish.AvailableQuantity}");

                return order;
            }
            finally
            {
                Console.WriteLine(
                    $"[{DateTime.Now:HH:mm:ss.fff}] " +
                    $"Order {orderId} → UNLOCK");
            }
        }
    }

    public async Task<Order> CancelOrder(
        int orderId)
    {
        await using var connection =
            new SqlConnection(ConnectionString);

        await connection.OpenAsync();

        const string selectSql = """
            SELECT
                Id,
                CustomerId,
                RestaurantId,
                Status
            FROM Orders
            WHERE Id = @OrderId;
            """;

        Order order;

        await using (
            var command =
                new SqlCommand(
                    selectSql,
                    connection))
        {
            command.Parameters.AddWithValue(
                "@OrderId",
                orderId);

            await using var reader =
                await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                throw new KeyNotFoundException(
                    "Заказ не найден.");

            order = new Order
            {
                Id = reader.GetInt32(0),
                CustomerId = reader.GetInt32(1),
                RestaurantId = reader.GetInt32(2),
                Status = reader.GetString(3)
            };
        }

        if (order.Status == "Cancelled")
            throw new InvalidOperationException(
                "Заказ уже отменен.");

        const string updateSql = """
            UPDATE Orders
            SET Status = N'Cancelled'
            WHERE Id = @OrderId;
            """;

        await using (
            var updateCommand =
                new SqlCommand(
                    updateSql,
                    connection))
        {
            updateCommand.Parameters.AddWithValue(
                "@OrderId",
                orderId);

            await updateCommand.ExecuteNonQueryAsync();
        }

        order.Status = "Cancelled";

        return order;
    }

    public async Task<Order> AssignDelivery(
        int orderId,
        string address)
    {
        if (string.IsNullOrWhiteSpace(address))
            throw new ArgumentException(
                "Адрес доставки не указан.");

        await using var connection =
            new SqlConnection(ConnectionString);

        await connection.OpenAsync();

        Order order;

        const string selectSql = """
            SELECT
                Id,
                CustomerId,
                RestaurantId,
                Status
            FROM Orders
            WHERE Id = @OrderId;
            """;

        await using (
            var command =
                new SqlCommand(
                    selectSql,
                    connection))
        {
            command.Parameters.AddWithValue(
                "@OrderId",
                orderId);

            await using var reader =
                await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                throw new KeyNotFoundException(
                    "Заказ не найден.");

            order = new Order
            {
                Id = reader.GetInt32(0),
                CustomerId = reader.GetInt32(1),
                RestaurantId = reader.GetInt32(2),
                Status = reader.GetString(3)
            };
        }

        if (order.Status == "Cancelled")
            throw new InvalidOperationException(
                "Нельзя назначить доставку отмененному заказу.");

        const string deliverySql = """
            INSERT INTO Deliveries
                (OrderId, Address, Status)
            VALUES
                (@OrderId, @Address, N'Assigned');
            """;

        await using (
            var deliveryCommand =
                new SqlCommand(
                    deliverySql,
                    connection))
        {
            deliveryCommand.Parameters.AddWithValue(
                "@OrderId",
                orderId);

            deliveryCommand.Parameters.AddWithValue(
                "@Address",
                address);

            await deliveryCommand.ExecuteNonQueryAsync();
        }

        order.Delivery = new Delivery
        {
            OrderId = orderId,
            Address = address,
            Status = "Assigned"
        };

        return order;
    }

    public async Task<object> CreateOrderWithoutTransaction(
    int customerId,
    int restaurantId,
    int dishId)
    {
        await using var connection =
            new SqlConnection(ConnectionString);

        await connection.OpenAsync();

        const string insertOrderSql = """
        INSERT INTO Orders
            (CustomerId, RestaurantId, Status)
        OUTPUT INSERTED.Id
        VALUES
            (@CustomerId, @RestaurantId, N'Created');
        """;

        int orderId;

        await using (
            var command =
                new SqlCommand(
                    insertOrderSql,
                    connection))
        {
            command.Parameters.AddWithValue(
                "@CustomerId",
                customerId);

            command.Parameters.AddWithValue(
                "@RestaurantId",
                restaurantId);

            orderId = Convert.ToInt32(
                await command.ExecuteScalarAsync());
        }

        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss.fff}] " +
            $"Transaction test: Order {orderId} created.");

        throw new InvalidOperationException(
            "Искусственная ошибка после создания заказа.");
    }


    public async Task<object> CreateOrderWithTransaction(
    int customerId,
    int restaurantId,
    int dishId,
    bool simulateError)
    {
        await using var connection =
            new SqlConnection(ConnectionString);

        await connection.OpenAsync();

        await using var transaction =
            await connection.BeginTransactionAsync();

        try
        {
            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss.fff}] " +
                "TRANSACTION BEGIN");

            const string insertOrderSql = """
            INSERT INTO Orders
                (CustomerId, RestaurantId, Status)
            OUTPUT INSERTED.Id
            VALUES
                (@CustomerId, @RestaurantId, N'Created');
            """;

            int orderId;

            await using (
                var command =
                    new SqlCommand(
                        insertOrderSql,
                        connection,
                        (SqlTransaction)transaction))
            {
                command.Parameters.AddWithValue(
                    "@CustomerId",
                    customerId);

                command.Parameters.AddWithValue(
                    "@RestaurantId",
                    restaurantId);

                orderId = Convert.ToInt32(
                    await command.ExecuteScalarAsync());
            }

            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss.fff}] " +
                $"Order {orderId} created.");

            const string updateDishSql = """
            UPDATE Dishes
            SET AvailableQuantity =
                AvailableQuantity - 1
            WHERE Id = @DishId
              AND AvailableQuantity > 0;
            """;

            await using (
                var command =
                    new SqlCommand(
                        updateDishSql,
                        connection,
                        (SqlTransaction)transaction))
            {
                command.Parameters.AddWithValue(
                    "@DishId",
                    dishId);

                int affectedRows =
                    await command.ExecuteNonQueryAsync();

                if (affectedRows != 1)
                {
                    throw new InvalidOperationException(
                        "Блюдо закончилось.");
                }
            }

            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss.fff}] " +
                "Dish quantity decreased.");

            const string insertItemSql = """
            INSERT INTO OrderItems
                (OrderId, DishId, Price)
            SELECT
                @OrderId,
                Id,
                Price
            FROM Dishes
            WHERE Id = @DishId;
            """;

            await using (
                var command =
                    new SqlCommand(
                        insertItemSql,
                        connection,
                        (SqlTransaction)transaction))
            {
                command.Parameters.AddWithValue(
                    "@OrderId",
                    orderId);

                command.Parameters.AddWithValue(
                    "@DishId",
                    dishId);

                await command.ExecuteNonQueryAsync();
            }

            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss.fff}] " +
                "Order item created.");

            if (simulateError)
            {
                throw new InvalidOperationException(
                    "Искусственная ошибка внутри транзакции.");
            }

            await transaction.CommitAsync();

            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss.fff}] " +
                "TRANSACTION COMMIT");

            return new
            {
                OrderId = orderId,
                Message = "Транзакция успешно завершена."
            };
        }
        catch
        {
            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss.fff}] " +
                "TRANSACTION ROLLBACK");

            await transaction.RollbackAsync();

            throw;
        }
    }
}