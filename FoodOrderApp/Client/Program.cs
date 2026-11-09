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
    Console.WriteLine("5. Synchronize time");
    Console.WriteLine("========== TRANSACTION ==========");
    Console.WriteLine("6. Order without transaction");
    Console.WriteLine("7. Order with transaction");
    Console.WriteLine("========== REPLICATION ==========");
    Console.WriteLine("8. Replication status");
    Console.WriteLine("9. Get available quantity");
    Console.WriteLine("10. Decrease quantity");
    Console.WriteLine("11. Simulate primary failure");
    Console.WriteLine("12. Recover primary");
    Console.WriteLine("13. Recover replica");
    Console.WriteLine("========== PUB/SUB ==========");
    Console.WriteLine("14. Test subscriber failure");
    Console.WriteLine("15. Retry queued events");
    Console.WriteLine("========== CONSENSUS ==========");
    Console.WriteLine("16. Show nodes");
    Console.WriteLine("17. Elect leader");
    Console.WriteLine("18. Simulate node failure");
    Console.WriteLine("19. Check heartbeat");
    Console.WriteLine("20. Set node vote");
    Console.WriteLine("21. Propose OrderStatus");
    Console.WriteLine("22. Run consensus experiment");
    Console.WriteLine("0. Exit");

    Console.Write("Select operation: ");

    string? choice = Console.ReadLine();

    if (choice == "0")
        break;

    if (choice == "5")
    {
        try
        {
            await SynchronizeTime();
        }
        catch (SocketException)
        {
            Console.WriteLine(
                "Error: server is unavailable.");
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"Time synchronization error: {ex.Message}");
        }

        continue;
    }

    if (choice == "6")
    {
        object transactionRequest =
            CreateOrderWithoutTransactionRequest();

        try
        {
            string response =
                await SendRequest(transactionRequest);

            PrintResponse(response);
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

        continue;
    }

    if (choice == "7")
    {
        object transactionRequest =
            CreateOrderWithTransactionRequest();

        try
        {
            string response =
                await SendRequest(transactionRequest);

            PrintResponse(response);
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

        continue;
    }


    if (choice is "8" or "9" or "10" or "11" or "12" or "13" or "14" or "15")
    {
        object replicationRequest = choice switch
        {
            "8" => new { operation = "GetReplicationStatus" },
            "9" => GetAvailableQuantityRequest(),
            "10" => DecreaseQuantityRequest(),
            "11" => new { operation = "SimulatePrimaryFailure" },
            "12" => new { operation = "RecoverPrimary" },
            "13" => new { operation = "RecoverReplica" },
            "14" => new { operation = "TestSubscriberFailure" },
            "15" => new { operation = "RetryQueuedEvents" },
            _ => throw new InvalidOperationException(
                "Unknown replication operation.")
        };

        try
        {
            string response = await SendRequest(replicationRequest);
            PrintResponse(response);
        }
        catch (SocketException)
        {
            Console.WriteLine("Error: server is unavailable.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Replication error: {ex.Message}");
        }

        continue;
    }


    if (choice is "16" or "17" or "18" or "19" or "20" or "21" or "22")
    {
        object consensusRequest = choice switch
        {
            "16" => new
            {
                operation = "ShowNodes"
            },

            "17" => new
            {
                operation = "ElectLeader"
            },

            "18" => CreateFailNodeRequest(),

            "19" => CreateHeartbeatRequest(),

            "20" => CreateSetVoteRequest(),

            "21" => CreateProposeOrderStatusRequest(),

            "22" => CreateConsensusExperimentRequest(),

            _ => throw new InvalidOperationException(
                "Unknown consensus operation.")
        };

        try
        {
            string response = await SendRequest(consensusRequest);
            PrintResponse(response);
        }
        catch (SocketException)
        {
            Console.WriteLine(
                "Error: server is unavailable.");
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"Consensus error: {ex.Message}");
        }

        continue;
    }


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
        string response =
            await SendRequest(request);

        Console.WriteLine();
        Console.WriteLine("Server response:");

        Console.WriteLine(
            JsonSerializer.Serialize(
                JsonSerializer.Deserialize<JsonElement>(
                    response),
                new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder =
                        JavaScriptEncoder
                            .UnsafeRelaxedJsonEscaping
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
    int customerId =
        int.Parse(Console.ReadLine()!);

    Console.Write("Restaurant ID: ");
    int restaurantId =
        int.Parse(Console.ReadLine()!);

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
    int orderId =
        int.Parse(Console.ReadLine()!);

    Console.Write("Dish ID: ");
    int dishId =
        int.Parse(Console.ReadLine()!);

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
    int orderId =
        int.Parse(Console.ReadLine()!);

    return new
    {
        operation = "CancelOrder",
        orderId
    };
}

static object AssignDeliveryRequest()
{
    Console.Write("Order ID: ");
    int orderId =
        int.Parse(Console.ReadLine()!);

    Console.Write("Delivery address: ");
    string address =
        Console.ReadLine()!;

    return new
    {
        operation = "AssignDelivery",
        orderId,
        address
    };
}

static object CreateOrderWithoutTransactionRequest()
{
    Console.Write("Customer ID: ");
    int customerId =
        int.Parse(Console.ReadLine()!);

    Console.Write("Restaurant ID: ");
    int restaurantId =
        int.Parse(Console.ReadLine()!);

    Console.Write("Dish ID: ");
    int dishId =
        int.Parse(Console.ReadLine()!);

    return new
    {
        operation = "CreateOrderWithoutTransaction",
        customerId,
        restaurantId,
        dishId
    };
}

static object CreateOrderWithTransactionRequest()
{
    Console.Write("Customer ID: ");
    int customerId =
        int.Parse(Console.ReadLine()!);

    Console.Write("Restaurant ID: ");
    int restaurantId =
        int.Parse(Console.ReadLine()!);

    Console.Write("Dish ID: ");
    int dishId =
        int.Parse(Console.ReadLine()!);

    Console.Write(
        "Simulate error? (y/n): ");

    string answer =
        Console.ReadLine() ?? "n";

    bool simulateError =
        answer.Equals(
            "y",
            StringComparison.OrdinalIgnoreCase);

    return new
    {
        operation = "CreateOrderWithTransaction",
        customerId,
        restaurantId,
        dishId,
        simulateError
    };
}


static object GetAvailableQuantityRequest()
{
    Console.Write("Dish ID: ");
    int dishId = int.Parse(Console.ReadLine()!);

    return new
    {
        operation = "GetAvailableQuantity",
        DishId = dishId
    };
}

static object DecreaseQuantityRequest()
{
    Console.Write("Dish ID: ");
    int dishId = int.Parse(Console.ReadLine()!);

    return new
    {
        operation = "DecreaseQuantity",
        DishId = dishId
    };
}


static async Task SynchronizeTime()
{
    TimeSpan clockOffset =
        TimeSpan.FromSeconds(7);

    DateTime localTime =
        DateTime.UtcNow + clockOffset;

    DateTime requestTime =
        DateTime.UtcNow;

    string response =
        await SendRequest(
            new
            {
                operation = "GetServerTime"
            });

    Console.WriteLine();
    Console.WriteLine("RAW SERVER RESPONSE:");
    Console.WriteLine(response);

    DateTime responseTime =
        DateTime.UtcNow;

    TimeSpan rtt =
        responseTime - requestTime;

    TimeSpan networkDelay =
        TimeSpan.FromTicks(
            rtt.Ticks / 2);

    using JsonDocument document =
        JsonDocument.Parse(response);

    string serverTimeText =
        document.RootElement
            .GetProperty("data")
            .GetProperty("serverTime")
            .GetString()!;

    DateTime serverTime =
        DateTime.Parse(
            serverTimeText).ToUniversalTime();

    TimeSpan offset =
        serverTime - localTime - networkDelay;

    DateTime correctedTime =
        localTime + offset;

    double differenceBefore =
        Math.Abs(
            (serverTime - localTime)
                .TotalMilliseconds);

    double differenceAfter =
        Math.Abs(
            (serverTime - correctedTime)
                .TotalMilliseconds);

    Console.WriteLine();
    Console.WriteLine(
        "=== TIME SYNCHRONIZATION ===");

    Console.WriteLine(
        $"Client local time : {localTime:O}");

    Console.WriteLine(
        $"Server time       : {serverTime:O}");

    Console.WriteLine(
        $"RTT               : " +
        $"{rtt.TotalMilliseconds:F2} ms");

    Console.WriteLine(
        $"RTT / 2           : " +
        $"{networkDelay.TotalMilliseconds:F2} ms");

    Console.WriteLine(
        $"Calculated offset : " +
        $"{offset.TotalMilliseconds:F2} ms");

    Console.WriteLine(
        $"Corrected time    : " +
        $"{correctedTime:O}");

    Console.WriteLine(
        $"Difference before : " +
        $"{differenceBefore:F2} ms");

    Console.WriteLine(
        $"Difference after  : " +
        $"{differenceAfter:F2} ms");
}

static void PrintResponse(string response)
{
    Console.WriteLine();
    Console.WriteLine("Server response:");

    Console.WriteLine(
        JsonSerializer.Serialize(
            JsonSerializer.Deserialize<JsonElement>(
                response),
            new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder =
                    JavaScriptEncoder
                        .UnsafeRelaxedJsonEscaping
            }));
}

static async Task<string> SendRequest(
    object request)
{
    using TcpClient client = new();

    await client.ConnectAsync(
        "127.0.0.1",
        5000);

    using NetworkStream stream =
        client.GetStream();

    string json =
        JsonSerializer.Serialize(request);

    byte[] data =
        Encoding.UTF8.GetBytes(json);

    await stream.WriteAsync(data);

    byte[] buffer = new byte[8192];

    int bytesRead =
        await stream.ReadAsync(buffer);

    return Encoding.UTF8.GetString(
        buffer,
        0,
        bytesRead);
}


static object CreateFailNodeRequest()
{
    Console.Write("Enter node ID to fail: ");
    int nodeId = int.Parse(Console.ReadLine()!);

    return new
    {
        operation = "FailNode",
        nodeId
    };
}


static object CreateHeartbeatRequest()
{
    Console.Write("Enter node ID: ");
    int nodeId = int.Parse(Console.ReadLine()!);

    return new
    {
        operation = "Heartbeat",
        nodeId
    };
}


static object CreateSetVoteRequest()
{
    Console.Write("Enter node ID: ");
    int nodeId = int.Parse(Console.ReadLine()!);

    Console.Write("Vote YES? (true/false): ");
    bool voteYes = bool.Parse(Console.ReadLine()!);

    return new
    {
        operation = "SetVote",
        nodeId,
        voteYes
    };
}


static object CreateProposeOrderStatusRequest()
{
    Console.Write("Enter OrderStatus: ");
    string status = Console.ReadLine() ?? "";

    return new
    {
        operation = "ProposeOrderStatus",
        status
    };
}


static object CreateConsensusExperimentRequest()
{
    Console.WriteLine("1. All nodes available");
    Console.WriteLine("2. One node failed");
    Console.WriteLine("3. Two nodes failed");
    Console.WriteLine("4. Three nodes failed");

    Console.Write("Select experiment: ");
    int experiment = int.Parse(Console.ReadLine()!);

    return new
    {
        operation = "RunConsensusExperiment",
        experiment
    };
}