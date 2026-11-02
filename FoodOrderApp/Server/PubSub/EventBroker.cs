namespace Server.PubSub;

public sealed class EventBroker
{
    private readonly object _sync = new();

    private readonly Dictionary<
        string,
        List<IEventSubscriber>> _subscriptions = new();

    private readonly System.Collections.Concurrent.ConcurrentQueue<
        (IEventSubscriber Subscriber, DomainEvent Event, int Attempts)>
        _retryQueue = new();

    private const int MaxAttempts = 3;

    public void Subscribe(
        IEventSubscriber subscriber,
        params string[] eventTypes)
    {
        ArgumentNullException.ThrowIfNull(subscriber);

        if (eventTypes.Length == 0)
            throw new ArgumentException(
                "At least one event type is required.");

        lock (_sync)
        {
            foreach (string eventType in eventTypes)
            {
                if (string.IsNullOrWhiteSpace(eventType))
                    throw new ArgumentException(
                        "Event type cannot be empty.");

                if (!_subscriptions.TryGetValue(
                    eventType, out var subscribers))
                {
                    subscribers = new List<IEventSubscriber>();
                    _subscriptions[eventType] = subscribers;
                }

                if (!subscribers.Any(
                    s => s.Name == subscriber.Name))
                {
                    subscribers.Add(subscriber);
                }
            }
        }

        Console.WriteLine(
            $"[Broker] {subscriber.Name} subscribed to: " +
            string.Join(", ", eventTypes));
    }

    public async Task<bool> PublishAsync(
        DomainEvent domainEvent)
    {
        if (domainEvent is null ||
            string.IsNullOrWhiteSpace(domainEvent.EventType) ||
            domainEvent.EntityId <= 0)
        {
            Console.WriteLine("[Broker] Invalid event.");
            return false;
        }

        IEventSubscriber[] targets;

        lock (_sync)
        {
            targets = _subscriptions.TryGetValue(
                domainEvent.EventType, out var subscribers)
                ? subscribers.ToArray()
                : Array.Empty<IEventSubscriber>();
        }

        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss.fff}] " +
            $"[Broker] Received {domainEvent.EventType}, " +
            $"EntityId={domainEvent.EntityId}, " +
            $"Subscribers={targets.Length}");

        if (targets.Length == 0)
        {
            Console.WriteLine(
                $"[Broker] No subscribers for " +
                $"{domainEvent.EventType}.");

            return true;
        }

        var tasks = targets.Select(
            subscriber => DeliverSafelyAsync(
                subscriber, domainEvent));

        bool[] results = await Task.WhenAll(tasks);

        return results.All(success => success);
    }


    private async Task<bool> DeliverSafelyAsync(
        IEventSubscriber subscriber,
        DomainEvent domainEvent)
    {
        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                Console.WriteLine(
                    $"[Broker] Delivering {domainEvent.EventType} " +
                    $"to {subscriber.Name}, attempt {attempt}/{MaxAttempts}");

                await subscriber.HandleAsync(domainEvent);

                Console.WriteLine(
                    $"[Broker] {subscriber.Name}: SUCCESS");

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"[Broker] {subscriber.Name}: FAILED " +
                    $"(attempt {attempt}/{MaxAttempts}) — {ex.Message}");

                if (attempt < MaxAttempts)
                {
                    await Task.Delay(1000);
                }
                else
                {
                    _retryQueue.Enqueue(
                        (subscriber, domainEvent, attempt));

                    Console.WriteLine(
                        $"[Broker] Event queued for retry: " +
                        $"{domainEvent.EventType}, " +
                        $"subscriber={subscriber.Name}");
                }
            }
        }

        return false;
    }


    public async Task RetryQueuedEventsAsync()
    {
        int count = _retryQueue.Count;

        for (int i = 0; i < count; i++)
        {
            if (!_retryQueue.TryDequeue(out var item))
                break;

            try
            {
                Console.WriteLine(
                    $"[Broker] Retrying queued event " +
                    $"{item.Event.EventType} for {item.Subscriber.Name}");

                await item.Subscriber.HandleAsync(item.Event);

                Console.WriteLine(
                    $"[Broker] Retry SUCCESS: {item.Subscriber.Name}");
            }
            catch (Exception ex)
            {
                _retryQueue.Enqueue(item);

                Console.WriteLine(
                    $"[Broker] Retry failed for {item.Subscriber.Name}: " +
                    ex.Message);
            }
        }
    }
}
