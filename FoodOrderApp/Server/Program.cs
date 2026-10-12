using Server.Models;
using Server.Services;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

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