namespace Server.PubSub;

public abstract class EventSubscriberBase : IEventSubscriber
{
    public string Name { get; }
    public bool IsAvailable { get; set; } = true;
    private readonly int _delayMs;

    protected EventSubscriberBase(string name, int delayMs)
    {
        Name = name;
        _delayMs = delayMs;
    }

    public async Task HandleAsync(
        DomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
            throw new InvalidOperationException(
                $"{Name} is UNAVAILABLE.");

        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss.fff}] " +
            $"[{Name}] Started: {domainEvent.EventType}");

        await Task.Delay(_delayMs, cancellationToken);

        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss.fff}] " +
            $"[{Name}] Processed {domainEvent.EventType}, " +
            $"EntityId={domainEvent.EntityId}");
    }
}

public sealed class LoggerSubscriber : EventSubscriberBase
{
    public LoggerSubscriber()
        : base("Logger", 1000) { }
}

public sealed class StockServiceSubscriber : EventSubscriberBase
{
    public StockServiceSubscriber()
        : base("StockService", 3000) { }
}

public sealed class DeliveryServiceSubscriber : EventSubscriberBase
{
    public DeliveryServiceSubscriber()
        : base("DeliveryService", 2000) { }
}

public sealed class AnalyticsServiceSubscriber : EventSubscriberBase
{
    public AnalyticsServiceSubscriber()
        : base("AnalyticsService", 1500) { }
}
