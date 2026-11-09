namespace Server.Consensus;

public sealed class Node
{
    private readonly Dictionary<int, Node> _knownNodes = new();

    public int Id { get; }

    public NodeStatus Status { get; private set; }

    public NodeRole Role { get; private set; }

    public bool VoteYes { get; set; } = true;

    public Node(int id)
    {
        if (id <= 0)
            throw new ArgumentOutOfRangeException(nameof(id));

        Id = id;
        Status = NodeStatus.AVAILABLE;
        Role = NodeRole.FOLLOWER;
    }

    public void AddKnownNode(Node node)
    {
        if (node.Id == Id)
            return;

        _knownNodes[node.Id] = node;
    }

    public IReadOnlyCollection<Node> GetKnownNodes()
    {
        return _knownNodes.Values;
    }

    public void SetStatus(NodeStatus status)
    {
        Status = status;

        if (status == NodeStatus.FAILED)
            Role = NodeRole.FOLLOWER;

        ConsensusLogger.Log(
            $"Node {Id} → {Status}, Role={Role}");
    }

    public void SetRole(NodeRole role)
    {
        if (Status == NodeStatus.FAILED &&
            role == NodeRole.LEADER)
        {
            throw new InvalidOperationException(
                $"Node {Id} is FAILED and cannot become LEADER.");
        }

        Role = role;

        ConsensusLogger.Log(
            $"Node {Id} → Role={Role}");
    }

    public async Task SendMessageAsync(
        int receiverId,
        string messageType,
        string content)
    {
        if (Status == NodeStatus.FAILED)
        {
            ConsensusLogger.Log(
                $"Node {Id} cannot send message: node is FAILED.");
            return;
        }

        if (!_knownNodes.TryGetValue(receiverId, out Node? receiver))
        {
            ConsensusLogger.Log(
                $"Node {Id}: receiver Node {receiverId} not found.");
            return;
        }

        var message = new NodeMessage(
            Id,
            receiverId,
            messageType,
            content,
            DateTime.UtcNow);

        ConsensusLogger.Log(
            $"Node {Id} → Node {receiverId}: {messageType}");

        await receiver.ReceiveMessageAsync(message);
    }

    public Task ReceiveMessageAsync(NodeMessage message)
    {
        if (Status == NodeStatus.FAILED)
        {
            ConsensusLogger.Log(
                $"Node {Id}: message rejected, node is FAILED.");
            return Task.CompletedTask;
        }

        if (message.ReceiverId != Id)
        {
            ConsensusLogger.Log(
                $"Node {Id}: invalid message receiver.");
            return Task.CompletedTask;
        }

        ConsensusLogger.Log(
            $"Node {Id} received {message.MessageType} " +
            $"from Node {message.SenderId}: {message.Content}");

        return Task.CompletedTask;
    }

    public Task<bool> HeartbeatAsync()
    {
        if (Status == NodeStatus.FAILED)
        {
            ConsensusLogger.Log(
                $"Node {Id} → NO RESPONSE");
            return Task.FromResult(false);
        }

        ConsensusLogger.Log(
            $"Node {Id} → ALIVE");

        return Task.FromResult(true);
    }
}