using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Encodings.Web;
using Server.Services;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

var listener = new TcpListener(IPAddress.Any, 5000);

var orderService = new OrderService();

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

    _ = Task.Run(async () =>
    {
        try
        {
            await ProcessClient(
                client,
                orderService,
                jsonOptions);
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"Client error: {ex.Message}");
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
    JsonSerializerOptions jsonOptions)
{
    using NetworkStream stream = client.GetStream();

    byte[] buffer = new byte[8192];

    int bytesRead = await stream.ReadAsync(buffer);

    if (bytesRead == 0)
        return;

    string json = Encoding.UTF8.GetString(
        buffer,
        0,
        bytesRead);

    Console.WriteLine($"Request: {json}");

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
            string operation =
                operationElement.GetString() ?? "";

            object result = operation switch
            {
                "CreateOrder" =>
                    CreateOrder(root, orderService),

                "AddDish" =>
                    AddDish(root, orderService),

                "CancelOrder" =>
                    CancelOrder(root, orderService),

                "AssignDelivery" =>
                    AssignDelivery(root, orderService),

                _ => throw new InvalidOperationException(
                    $"Unknown operation: {operation}")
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

    byte[] responseBytes =
        Encoding.UTF8.GetBytes(response);

    await stream.WriteAsync(responseBytes);
}

static object CreateOrder(
    JsonElement root,
    OrderService service)
{
    int customerId =
        root.GetProperty("customerId").GetInt32();

    int restaurantId =
        root.GetProperty("restaurantId").GetInt32();

    return service.CreateOrder(
        customerId,
        restaurantId);
}

static object AddDish(
    JsonElement root,
    OrderService service)
{
    int orderId =
        root.GetProperty("orderId").GetInt32();

    int dishId =
        root.GetProperty("dishId").GetInt32();

    return service.AddDish(
        orderId,
        dishId);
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