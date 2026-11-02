using Server.PubSub;

namespace Tests;

public class PubSubTests
{
    private sealed class TestSubscriber : IEventSubscriber
    {
        public string Name { get; }
        public bool ShouldFail { get; set; }
        public int CallCount { get; private set; }
        public List<DomainEvent> ReceivedEvents { get; } = new();

        public TestSubscriber(string name)
        {
            Name = name;
        }

        public Task HandleAsync(
            DomainEvent domainEvent,
            CancellationToken cancellationToken)
        {
            CallCount++;

            if (ShouldFail)
            {
                throw new InvalidOperationException(
                    $"{Name} failed");
            }

            ReceivedEvents.Add(domainEvent);
            return Task.CompletedTask;
        }
    }

    private static DomainEvent CreateTestEvent(
        string eventType = "OrderCreated",
        int entityId = 1)
    {
        return DomainEvent.Create(
            eventType,
            entityId,
            clientId: 1);
    }

    [Fact]
    public async Task PublishAsync_SubscribedSubscriber_ReceivesEvent()
    {
        var broker = new EventBroker();
        var subscriber = new TestSubscriber("TestSubscriber");

        broker.Subscribe(subscriber, "OrderCreated");

        var domainEvent = CreateTestEvent();

        bool result = await broker.PublishAsync(domainEvent);

        Assert.True(result);
        Assert.Single(subscriber.ReceivedEvents);
        Assert.Equal(
            "OrderCreated",
            subscriber.ReceivedEvents[0].EventType);
    }

    [Fact]
    public async Task PublishAsync_UnsubscribedSubscriber_DoesNotReceiveEvent()
    {
        var broker = new EventBroker();
        var subscriber = new TestSubscriber("TestSubscriber");

        broker.Subscribe(subscriber, "OrderCancelled");

        bool result = await broker.PublishAsync(
            CreateTestEvent("OrderCreated"));

        Assert.True(result);
        Assert.Empty(subscriber.ReceivedEvents);
        Assert.Equal(0, subscriber.CallCount);
    }

    [Fact]
    public async Task PublishAsync_MultipleSubscribers_DeliversToAll()
    {
        var broker = new EventBroker();

        var first = new TestSubscriber("First");
        var second = new TestSubscriber("Second");
        var third = new TestSubscriber("Third");

        broker.Subscribe(first, "OrderCreated");
        broker.Subscribe(second, "OrderCreated");
        broker.Subscribe(third, "OrderCreated");

        bool result = await broker.PublishAsync(CreateTestEvent());

        Assert.True(result);
        Assert.Single(first.ReceivedEvents);
        Assert.Single(second.ReceivedEvents);
        Assert.Single(third.ReceivedEvents);
    }

    [Fact]
    public async Task PublishAsync_FailingSubscriber_OtherSubscribersStillReceiveEvent()
    {
        var broker = new EventBroker();

        var failing = new TestSubscriber("Failing")
        {
            ShouldFail = true
        };

        var working = new TestSubscriber("Working");

        broker.Subscribe(failing, "OrderCreated");
        broker.Subscribe(working, "OrderCreated");

        bool result = await broker.PublishAsync(CreateTestEvent());

        Assert.False(result);
        Assert.Equal(3, failing.CallCount);
        Assert.Single(working.ReceivedEvents);
    }

    [Fact]
    public async Task RetryQueuedEventsAsync_RecoveredSubscriber_ReceivesEvent()
    {
        var broker = new EventBroker();

        var subscriber = new TestSubscriber("Recovering")
        {
            ShouldFail = true
        };

        broker.Subscribe(subscriber, "OrderCreated");

        bool initialResult =
            await broker.PublishAsync(CreateTestEvent());

        Assert.False(initialResult);
        Assert.Equal(3, subscriber.CallCount);

        subscriber.ShouldFail = false;

        await broker.RetryQueuedEventsAsync();

        Assert.Single(subscriber.ReceivedEvents);
        Assert.Equal(4, subscriber.CallCount);
    }

    [Fact]
    public async Task PublishAsync_NoSubscribers_CompletesSuccessfully()
    {
        var broker = new EventBroker();

        bool result = await broker.PublishAsync(CreateTestEvent());

        Assert.True(result);
    }
}
