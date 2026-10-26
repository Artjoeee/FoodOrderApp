using Server.Models;
using Server.Services;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

const string PrimaryConnectionString =
    "Server=127.0.0.1,14333;" +
    "Database=FoodOrderPrimaryDb;" +
    "User Id=sa;" +
    "Password=YourStrong@Password123;" +
    "TrustServerCertificate=True;";

const string ReplicaConnectionString =
    "Server=127.0.0.1,14333;" +
    "Database=FoodOrderReplicaDb;" +
    "User Id=sa;" +
    "Password=YourStrong@Password123;" +
    "TrustServerCertificate=True;";

var replicationManager = new ReplicationManager(
    PrimaryConnectionString,
    ReplicaConnectionString);

var listener = new TcpListener(IPAddress.Any, 5000);

var orderService = new OrderService();

int clientCounter = 0;

var jsonOptions = new JsonSerializerOptions
{
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
};

listener.Start();

Console.WriteLine("Server started.");
Console.WriteLine("Waiting for connections...");

while (true)
{
    TcpClient client = await listener.AcceptTcpClientAsync();

    int clientId = Interlocked.Increment(ref clientCounter);

    _ = Task.Run(async () =>
    {
        try
        {
            await ProcessClient(
                client,
                orderService,
                replicationManager,
                jsonOptions,
                clientId);
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"Client {clientId} error: {ex.Message}");
        }
        finally
        {
            client.Close();
        }
    });
}

static async Task ProcessClient(
    TcpClient client,
    OrderService orderService,
    ReplicationManager replicationManager,
    JsonSerializerOptions jsonOptions,
    int clientId)
{
    string operationName = "Unknown";

    int taskId = Task.CurrentId ?? -1;

    Console.WriteLine(
        $"[{DateTime.Now:HH:mm:ss.fff}] " +
        $"Client {clientId} START " +
        $"Task={taskId}");

    using NetworkStream stream = client.GetStream();

    byte[] buffer = new byte[8192];

    int bytesRead = await stream.ReadAsync(buffer);

    if (bytesRead == 0)
    {
        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss.fff}] " +
            $"Client {clientId} disconnected.");

        return;
    }

    string json = Encoding.UTF8.GetString(
        buffer,
        0,
        bytesRead);

    Console.WriteLine(
        $"Client {clientId} Request: {json}");

    string response;

    try
    {
        using JsonDocument document =
            JsonDocument.Parse(json);

        JsonElement root = document.RootElement;

        if (!root.TryGetProperty(
                "operation",
                out JsonElement operationElement))
        {
            response = CreateError(
                "Operation is required.",
                jsonOptions);
        }
        else
        {
            operationName =
                operationElement.GetString() ?? "Unknown";

            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss.fff}] " +
                $"Client {clientId} → " +
                $"Operation: {operationName} " +
                $"Task={Task.CurrentId ?? -1}");

            if (operationName == "GetServerTime")
            {
                await Task.Delay(1000);
            }
            else
            {
                await Task.Delay(10000);
            }

            object result = operationName switch
            {
                // Операции ЛР4
                "CreateOrder" =>
                    await CreateOrder(root, orderService),

                "AddDish" =>
                    await AddDish(root, orderService),

                "CancelOrder" =>
                    CancelOrder(root, orderService),

                "AssignDelivery" =>
                    AssignDelivery(root, orderService),

                "CreateOrderWithoutTransaction" =>
                    await CreateOrderWithoutTransaction(
                        root,
                        orderService),

                "CreateOrderWithTransaction" =>
                    await CreateOrderWithTransaction(
                        root,
                        orderService),

                "GetServerTime" =>
                    GetServerTime(),

                // Операции ЛР5: репликация и отказоустойчивость
                "GetReplicationStatus" =>
                    await GetReplicationStatus(replicationManager),

                "GetAvailableQuantity" =>
                    await GetAvailableQuantity(
                        root,
                        replicationManager),

                "DecreaseQuantity" =>
                    await DecreaseQuantity(
                        root,
                        replicationManager),

                "SimulatePrimaryFailure" =>
                    await SimulatePrimaryFailure(replicationManager),

                "RecoverPrimary" =>
                    await RecoverPrimary(replicationManager),

                "RecoverReplica" =>
                    await RecoverReplica(replicationManager),

                _ => throw new InvalidOperationException(
                    $"Unknown operation: {operationName}")
            };

            response = JsonSerializer.Serialize(
                new
                {
                    success = true,
                    message =
                        "Operation completed successfully.",
                    data = result
                },
                jsonOptions);
        }
    }
    catch (JsonException)
    {
        response = CreateError(
            "Invalid JSON.",
            jsonOptions);
    }
    catch (ArgumentException ex)
    {
        response = CreateError(
            ex.Message,
            jsonOptions);
    }
    catch (KeyNotFoundException ex)
    {
        response = CreateError(
            ex.Message,
            jsonOptions);
    }
    catch (InvalidOperationException ex)
    {
        response = CreateError(
            ex.Message,
            jsonOptions);
    }
    catch (Exception ex)
    {
        response = CreateError(
            $"Server error: {ex.Message}",
            jsonOptions);
    }

    Console.WriteLine(
        $"[{DateTime.Now:HH:mm:ss.fff}] " +
        $"Client {clientId} END " +
        $"Operation={operationName} " +
        $"Task={Task.CurrentId ?? -1}");

    byte[] responseBytes =
        Encoding.UTF8.GetBytes(response);

    await stream.WriteAsync(responseBytes);
}

static async Task<Order> CreateOrder(
    JsonElement root,
    OrderService service)
{
    int customerId =
        root.GetProperty("customerId").GetInt32();

    int restaurantId =
        root.GetProperty("restaurantId").GetInt32();

    return await service.CreateOrder(
        customerId,
        restaurantId);
}

static async Task<Order> AddDish(
    JsonElement root,
    OrderService service)
{
    int orderId = root.GetProperty("orderId").GetInt32();
    int dishId = root.GetProperty("dishId").GetInt32();

    return await service.AddDish(orderId, dishId);
}

static object CancelOrder(
    JsonElement root,
    OrderService service)
{
    int orderId =
        root.GetProperty("orderId").GetInt32();

    return service.CancelOrder(orderId);
}

static object AssignDelivery(
    JsonElement root,
    OrderService service)
{
    int orderId =
        root.GetProperty("orderId").GetInt32();

    string address =
        root.GetProperty("address").GetString() ?? "";

    return service.AssignDelivery(
        orderId,
        address);
}

static async Task<object> CreateOrderWithoutTransaction(
    JsonElement root,
    OrderService service)
{
    int customerId =
        root.GetProperty("customerId").GetInt32();

    int restaurantId =
        root.GetProperty("restaurantId").GetInt32();

    int dishId =
        root.GetProperty("dishId").GetInt32();

    return await service.CreateOrderWithoutTransaction(
        customerId,
        restaurantId,
        dishId);
}

static async Task<object> CreateOrderWithTransaction(
    JsonElement root,
    OrderService service)
{
    int customerId =
        root.GetProperty("customerId").GetInt32();

    int restaurantId =
        root.GetProperty("restaurantId").GetInt32();

    int dishId =
        root.GetProperty("dishId").GetInt32();

    bool simulateError =
        root.TryGetProperty(
            "simulateError",
            out JsonElement errorElement)
        && errorElement.GetBoolean();

    return await service.CreateOrderWithTransaction(
        customerId,
        restaurantId,
        dishId,
        simulateError);
}

static string CreateError(
    string message,
    JsonSerializerOptions jsonOptions)
{
    return JsonSerializer.Serialize(
        new
        {
            success = false,
            message
        },
        jsonOptions);
}

static object GetServerTime()
{
    DateTime serverTime = DateTime.UtcNow;

    Console.WriteLine(
        $"[{DateTime.Now:HH:mm:ss.fff}] " +
        $"GetServerTime → {serverTime:O}");

    return new
    {
        operation = "GetServerTime",
        serverTime = serverTime
    };
}

static async Task<object> GetReplicationStatus(
    ReplicationManager manager)
{
    await manager.CheckAvailabilityAsync();

    return new
    {
        Success = true,
        PrimaryState = manager.PrimaryState.ToString(),
        ReplicaState = manager.ReplicaState.ToString(),
        FailoverActive = manager.IsFailoverActive
    };
}

static async Task<object> GetAvailableQuantity(
    JsonElement root,
    ReplicationManager manager)
{
    int dishId = root.GetProperty("DishId").GetInt32();

    int quantity = await manager.GetAvailableQuantityAsync(dishId);

    return new
    {
        Success = true,
        DishId = dishId,
        AvailableQuantity = quantity
    };
}

static async Task<object> DecreaseQuantity(
    JsonElement root,
    ReplicationManager manager)
{
    int dishId = root.GetProperty("DishId").GetInt32();

    bool success = await manager.DecreaseQuantityAsync(dishId);

    return new
    {
        Success = success,
        Message = success
            ? "Количество порций изменено."
            : "Не удалось изменить количество порций."
    };
}

static async Task<object> SimulatePrimaryFailure(
    ReplicationManager manager)
{
    await manager.SimulatePrimaryFailureAsync();

    return new
    {
        Success = true,
        Message = "Имитация отказа Primary выполнена."
    };
}

static async Task<object> RecoverPrimary(
    ReplicationManager manager)
{
    await manager.RecoverPrimaryAsync();

    return new
    {
        Success = true,
        Message = "Запрос на восстановление Primary выполнен."
    };
}

static async Task<object> RecoverReplica(
    ReplicationManager manager)
{
    await manager.RecoverReplicaAsync();

    return new
    {
        Success = true,
        Message = "Запрос на восстановление Replica выполнен."
    };
}