namespace Server.PubSub;

public sealed record DomainEvent(
    string EventType,
    int EntityId,
    DateTime Timestamp,
    int ClientId,
    Dictionary<string, string> Data)
{
    public static DomainEvent Create(
        string eventType,
        int entityId,
        int clientId,
        Dictionary<string, string>? data = null)
    {
        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException(
                "Event type cannot be empty.");

        if (entityId <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(entityId));

        return new DomainEvent(
            eventType,
            entityId,
            DateTime.UtcNow,
            clientId,
            data ?? new Dictionary<string, string>());
    }
}
