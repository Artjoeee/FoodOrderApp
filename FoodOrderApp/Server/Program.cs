using Server.Consensus;
using Server.Models;
using Server.PubSub;
using Server.Services;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

string appMode =
    Environment.GetEnvironmentVariable("APP_MODE")
    ?? "default";
Console.WriteLine($"Application mode: {appMode}");

string PrimaryConnectionString =
    Environment.GetEnvironmentVariable("PRIMARY_DB_CONNECTION")
    ?? throw new InvalidOperationException(
        "PRIMARY_DB_CONNECTION is not configured.");

string ReplicaConnectionString =
    Environment.GetEnvironmentVariable("REPLICA_DB_CONNECTION")
    ?? throw new InvalidOperationException(
        "REPLICA_DB_CONNECTION is not configured.");

var replicationManager = new ReplicationManager(
    PrimaryConnectionString,
    ReplicaConnectionString);


var eventBroker = new EventBroker();
var deliveryBroker = new EventBroker();

var eventPublisher = new EventPublisher(
    eventBroker,
    deliveryBroker);

var loggerSubscriber = new LoggerSubscriber();
var stockSubscriber = new StockServiceSubscriber();
var deliverySubscriber = new DeliveryServiceSubscriber();
var analyticsSubscriber = new AnalyticsServiceSubscriber();

stockSubscriber.IsAvailable = false;

eventBroker.Subscribe(
    loggerSubscriber,
    "OrderCreated",
    "OrderCancelled");

eventBroker.Subscribe(
    stockSubscriber,
    "OrderCreated");

eventBroker.Subscribe(
    analyticsSubscriber,
    "OrderCreated",
    "OrderCancelled");


deliveryBroker.Subscribe(
    loggerSubscriber,
    "DeliveryAssigned");

deliveryBroker.Subscribe(
    deliverySubscriber,
    "DeliveryAssigned");

deliveryBroker.Subscribe(
    analyticsSubscriber,
    "DeliveryAssigned");


var consensusCluster = new ConsensusCluster(5);


var listener = new TcpListener(IPAddress.Any, 5000);

var orderService = new OrderService();

int clientCounter = 0;

var jsonOptions = new JsonSerializerOptions
{
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
};

listener.Start();

Console.WriteLine("Jenkins build test #1");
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
                eventPublisher,
                eventBroker,
                deliveryBroker,
                stockSubscriber,
                jsonOptions,
                clientId,
                consensusCluster);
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
    EventPublisher eventPublisher,
    EventBroker eventBroker,
    EventBroker deliveryBroker,
    StockServiceSubscriber stockSubscriber,
    JsonSerializerOptions jsonOptions,
    int clientId,
    ConsensusCluster consensusCluster)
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
                    await CreateOrderAndPublish(
                        root, orderService, eventPublisher, clientId),

                "AddDish" =>
                    await AddDish(root, orderService),

                "CancelOrder" =>   
                    await CancelOrderAndPublish(
                        root, orderService, eventPublisher, clientId),

                "AssignDelivery" => 
                    await AssignDeliveryAndPublish(
                        root, orderService, eventPublisher, clientId),

                "CreateOrderWithoutTransaction" =>
                    await CreateOrderWithoutTransaction(
                        root, orderService),

                "CreateOrderWithTransaction" =>
                    await CreateOrderWithTransaction(
                        root, orderService),

                "GetServerTime" =>
                    GetServerTime(),

                "GetReplicationStatus" =>
                    await GetReplicationStatus(replicationManager),

                "GetAvailableQuantity" =>
                    await GetAvailableQuantity(root, replicationManager),

                "DecreaseQuantity" =>
                    await DecreaseQuantity(root, replicationManager),

                "SimulatePrimaryFailure" =>
                    await SimulatePrimaryFailure(replicationManager),

                "RecoverPrimary" =>
                    await RecoverPrimary(replicationManager),

                "RecoverReplica" =>
                    await RecoverReplica(replicationManager),

                "TestSubscriberFailure" =>
                    await TestSubscriberFailure(eventPublisher, clientId),

                "RetryQueuedEvents" =>
                    await RetryQueuedEvents(
                        eventBroker, deliveryBroker, stockSubscriber),

                "ShowNodes" =>
                    ShowNodes(consensusCluster),

                "ElectLeader" =>
                    ElectLeader(consensusCluster),

                "FailNode" =>
                    await FailNode(root, consensusCluster),

                "Heartbeat" =>
                    await Heartbeat(root, consensusCluster),

                "SetVote" =>
                    SetVote(root, consensusCluster),

                "ProposeOrderStatus" =>
                    await ProposeOrderStatus(root, consensusCluster),

                "RunConsensusExperiment" =>
                    await RunConsensusExperiment(root, consensusCluster),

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

static async Task<object> CancelOrder(
    JsonElement root,
    OrderService service)
{
    int orderId = root.GetProperty("orderId").GetInt32();

    return await service.CancelOrder(orderId);
}

static async Task<object> AssignDelivery(
    JsonElement root,
    OrderService service)
{
    int orderId = root.GetProperty("orderId").GetInt32();
    string address = root.GetProperty("address").GetString() ?? "";

    return await service.AssignDelivery(orderId, address);
}


static async Task<Order> CreateOrderAndPublish(
    JsonElement root,
    OrderService service,
    EventPublisher publisher,
    int clientId)
{
    Order order = await CreateOrder(root, service);

    var domainEvent = DomainEvent.Create(
        "OrderCreated",
        order.Id,
        clientId,
        new Dictionary<string, string>
        {
            ["OrderId"] = order.Id.ToString()
        });

    await publisher.PublishAsync(domainEvent);

    return order;
}

static async Task<object> CancelOrderAndPublish(
    JsonElement root,
    OrderService service,
    EventPublisher publisher,
    int clientId)
{
    int orderId = root.GetProperty("orderId").GetInt32();

    object result = await CancelOrder(root, service);

    if (IndicatesSuccess(result))
    {
        var domainEvent = DomainEvent.Create(
            "OrderCancelled",
            orderId,
            clientId,
            new Dictionary<string, string>
            {
                ["OrderId"] = orderId.ToString()
            });

        await publisher.PublishAsync(domainEvent);
    }

    return result;
}

static async Task<object> AssignDeliveryAndPublish(
    JsonElement root,
    OrderService service,
    EventPublisher publisher,
    int clientId)
{
    int orderId = root.GetProperty("orderId").GetInt32();

    object result = await AssignDelivery(root, service);

    if (IndicatesSuccess(result))
    {
        string address = root.GetProperty("address").GetString() ?? "";

        var domainEvent = DomainEvent.Create(
            "DeliveryAssigned",
            orderId,
            clientId,
            new Dictionary<string, string>
            {
                ["OrderId"] = orderId.ToString(),
                ["Address"] = address
            });

        await publisher.PublishAsync(domainEvent);
    }

    return result;
}

static bool IndicatesSuccess(object? result)
{
    if (result is bool booleanResult)
        return booleanResult;

    if (result is null)
        return false;

    var property =
        result.GetType().GetProperty("Success")
        ?? result.GetType().GetProperty("success");

    if (property?.PropertyType == typeof(bool))
        return (bool)property.GetValue(result)!;

    return true;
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

static async Task<object> TestSubscriberFailure(
    EventPublisher publisher,
    int clientId)
{
    var domainEvent = DomainEvent.Create(
        "OrderCreated",
        999,
        clientId);

    bool success = await publisher.PublishAsync(domainEvent);

    return new
    {
        Success = success,
        Message = "Тест отказа подписчика завершён."
    };
}

static async Task<object> RetryQueuedEvents(
    EventBroker orderBroker,
    EventBroker deliveryBroker,
    StockServiceSubscriber stockSubscriber)
{
    stockSubscriber.IsAvailable = true;

    await orderBroker.RetryQueuedEventsAsync();
    await deliveryBroker.RetryQueuedEventsAsync();

    return new
    {
        Success = true,
        Message =
            "StockService восстановлен. " +
            "Очереди обоих брокеров проверены."
    };
}


static object ShowNodes(ConsensusCluster cluster)
{
    return cluster.Nodes.Select(node => new
    {
        node.Id,
        Status = node.Status.ToString(),
        Role = node.Role.ToString(),
        node.VoteYes
    }).ToList();
}


static object ElectLeader(ConsensusCluster cluster)
{
    var leader = cluster.ElectLeader();

    return new
    {
        Success = leader != null,
        LeaderId = leader?.Id,
        Message = leader != null
            ? $"Node {leader.Id} elected as LEADER"
            : "Leader election failed: majority unavailable"
    };
}


static async Task<object> FailNode(
    JsonElement root,
    ConsensusCluster cluster)
{
    int nodeId = root.GetProperty("nodeId").GetInt32();

    await cluster.FailNodeAsync(nodeId);

    return new
    {
        Success = true,
        Message = $"Node {nodeId} failure simulated"
    };
}


static async Task<object> Heartbeat(
    JsonElement root,
    ConsensusCluster cluster)
{
    int nodeId = root.GetProperty("nodeId").GetInt32();

    bool alive = await cluster.CheckHeartbeatAsync(nodeId);

    return new
    {
        NodeId = nodeId,
        Available = alive,
        Status = alive ? "AVAILABLE" : "FAILED"
    };
}


static object SetVote(
    JsonElement root,
    ConsensusCluster cluster)
{
    int nodeId = root.GetProperty("nodeId").GetInt32();
    bool voteYes = root.GetProperty("voteYes").GetBoolean();

    var node = cluster.Nodes.FirstOrDefault(n => n.Id == nodeId);

    if (node == null)
    {
        throw new ArgumentException($"Node {nodeId} not found.");
    }

    if (node.Status == NodeStatus.FAILED)
    {
        throw new InvalidOperationException(
            $"Node {nodeId} is FAILED and cannot vote.");
    }

    node.VoteYes = voteYes;

    ConsensusLogger.Log(
        $"Node {nodeId} vote preference set to " +
        (voteYes ? "YES" : "NO"));

    return new
    {
        Success = true,
        NodeId = nodeId,
        Vote = voteYes ? "YES" : "NO"
    };
}


static async Task<object> ProposeOrderStatus(
    JsonElement root,
    ConsensusCluster cluster)
{
    string status =
        root.GetProperty("status").GetString() ?? "";

    if (string.IsNullOrWhiteSpace(status))
    {
        throw new ArgumentException("Order status cannot be empty.");
    }

    return await cluster.ProposeAsync(
        $"OrderStatus={status}");
}


static async Task<object> RunConsensusExperiment(
    JsonElement root,
    ConsensusCluster cluster)
{
    int experiment = root.GetProperty("experiment").GetInt32();

    foreach (var node in cluster.Nodes)
    {
        node.SetStatus(NodeStatus.AVAILABLE);
        node.VoteYes = true;
    }

    int[] failedNodes = experiment switch
    {
        1 => Array.Empty<int>(),
        2 => new[] { 5 },
        3 => new[] { 4, 5 },
        4 => new[] { 3, 4, 5 },
        _ => throw new ArgumentOutOfRangeException(
            nameof(experiment),
            "Experiment must be from 1 to 4.")
    };

    ConsensusLogger.Log(
        $"========== EXPERIMENT {experiment} ==========");

    foreach (int nodeId in failedNodes)
    {
        var node = cluster.Nodes.First(n => n.Id == nodeId);
        node.SetStatus(NodeStatus.FAILED);
    }

    var leader = cluster.ElectLeader();

    var result = await cluster.ProposeAsync(
        $"OrderStatus=Confirmed");

    return new
    {
        Experiment = experiment,
        FailedNodes = failedNodes,
        AvailableNodes = result.AvailableNodes,
        LeaderId = leader?.Id,
        YesVotes = result.YesVotes,
        NoVotes = result.NoVotes,
        Majority = result.Majority,
        ConsensusAchieved = result.ConsensusAchieved,
        Message = result.ConsensusAchieved
            ? "CONSENSUS ACHIEVED"
            : "CONSENSUS NOT ACHIEVED"
    };
}