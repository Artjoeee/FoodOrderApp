namespace Server.PubSub;

public interface IEventSubscriber
{
    string Name { get; }

    Task HandleAsync(
        DomainEvent domainEvent,
        CancellationToken cancellationToken = default);
}
