namespace Server.PubSub;

public sealed class EventPublisher
{
    private readonly EventBroker _orderBroker;
    private readonly EventBroker _deliveryBroker;

    public EventPublisher(
        EventBroker orderBroker,
        EventBroker deliveryBroker)
    {
        _orderBroker = orderBroker;
        _deliveryBroker = deliveryBroker;
    }

    public async Task<bool> PublishAsync(DomainEvent domainEvent)
    {
        Console.WriteLine(
            $"[Publisher] Publishing {domainEvent.EventType}, " +
            $"EntityId={domainEvent.EntityId}");

        EventBroker broker = domainEvent.EventType switch
        {
            "OrderCreated" => _orderBroker,
            "OrderCancelled" => _orderBroker,
            "DeliveryAssigned" => _deliveryBroker,
            _ => throw new InvalidOperationException(
                $"Unknown event type: {domainEvent.EventType}")
        };

        bool success = await broker.PublishAsync(domainEvent);

        Console.WriteLine(
            $"[Publisher] Result: " +
            (success ? "SUCCESS" : "PARTIAL FAILURE"));

        return success;
    }
}