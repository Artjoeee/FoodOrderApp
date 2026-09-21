using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Encodings.Web;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

while (true)
{
    Console.WriteLine();
    Console.WriteLine("=== FOOD ORDER CLIENT ===");
    Console.WriteLine("1. Create order");
    Console.WriteLine("2. Add dish");
    Console.WriteLine("3. Cancel order");
    Console.WriteLine("4. Assign delivery");
    Console.WriteLine("0. Exit");
    Console.Write("Select operation: ");

    string? choice = Console.ReadLine();

    if (choice == "0")
        break;

    object? request = choice switch
    {
        "1" => CreateOrderRequest(),
        "2" => AddDishRequest(),
        "3" => CancelOrderRequest(),
        "4" => AssignDeliveryRequest(),
        _ => null
    };

    if (request == null)
    {
        Console.WriteLine("Unknown operation.");
        continue;
    }

    try
    {
        string response = await SendRequest(request);

        Console.WriteLine();
        Console.WriteLine("Server response:");

        Console.WriteLine(
            JsonSerializer.Serialize(
                JsonSerializer.Deserialize<JsonElement>(response),
                new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                }));
    }
    catch (SocketException)
    {
        Console.WriteLine(
            "Error: server is unavailable.");
    }
    catch (Exception ex)
    {
        Console.WriteLine(
            $"Network error: {ex.Message}");
    }
}

static object CreateOrderRequest()
{
    Console.Write("Customer ID: ");
    int customerId = int.Parse(Console.ReadLine()!);

    Console.Write("Restaurant ID: ");
    int restaurantId = int.Parse(Console.ReadLine()!);

    return new
    {
        operation = "CreateOrder",
        customerId,
        restaurantId
    };
}

static object AddDishRequest()
{
    Console.Write("Order ID: ");
    int orderId = int.Parse(Console.ReadLine()!);

    Console.Write("Dish ID: ");
    int dishId = int.Parse(Console.ReadLine()!);

    return new
    {
        operation = "AddDish",
        orderId,
        dishId
    };
}

static object CancelOrderRequest()
{
    Console.Write("Order ID: ");
    int orderId = int.Parse(Console.ReadLine()!);

    return new
    {
        operation = "CancelOrder",
        orderId
    };
}

static object AssignDeliveryRequest()
{
    Console.Write("Order ID: ");
    int orderId = int.Parse(Console.ReadLine()!);

    Console.Write("Delivery address: ");
    string address = Console.ReadLine()!;

    return new
    {
        operation = "AssignDelivery",
        orderId,
        address
    };
}

static async Task<string> SendRequest(object request)
{
    using TcpClient client = new();

    await client.ConnectAsync("127.0.0.1", 5000);

    using NetworkStream stream = client.GetStream();

    string json = JsonSerializer.Serialize(request);

    byte[] data = Encoding.UTF8.GetBytes(json);

    await stream.WriteAsync(data);

    byte[] buffer = new byte[8192];

    int bytesRead = await stream.ReadAsync(buffer);

    return Encoding.UTF8.GetString(
        buffer,
        0,
        bytesRead);
}