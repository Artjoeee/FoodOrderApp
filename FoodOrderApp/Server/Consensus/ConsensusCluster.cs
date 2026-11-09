namespace Server.Consensus;

public sealed class ConsensusCluster
{
    private readonly List<Node> _nodes = new();

    public IReadOnlyList<Node> Nodes => _nodes;

    public int Majority => (_nodes.Count / 2) + 1;

    public Node? Leader =>
        _nodes.FirstOrDefault(
            n => n.Role == NodeRole.LEADER &&
                 n.Status == NodeStatus.AVAILABLE);

    public ConsensusCluster(int nodeCount = 5)
    {
        if (nodeCount < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(nodeCount),
                "Cluster must contain at least one node.");
        }

        for (int i = 1; i <= nodeCount; i++)
        {
            _nodes.Add(new Node(i));
        }

        foreach (var node in _nodes)
        {
            foreach (var otherNode in _nodes)
            {
                node.AddKnownNode(otherNode);
            }
        }

        ConsensusLogger.Log(
            $"Cluster created. Nodes={nodeCount}, Majority={Majority}");
    }

    public List<Node> GetAvailableNodes()
    {
        return _nodes
            .Where(n => n.Status == NodeStatus.AVAILABLE)
            .ToList();
    }

    public Node? ElectLeader()
    {
        ConsensusLogger.Log("Election started");

        foreach (var node in _nodes)
        {
            if (node.Status == NodeStatus.AVAILABLE)
            {
                node.SetRole(NodeRole.FOLLOWER);
            }
        }

        var availableNodes = GetAvailableNodes();

        foreach (var node in _nodes)
        {
            ConsensusLogger.Log(
                $"Node {node.Id} {node.Status}");
        }

        if (availableNodes.Count < Majority)
        {
            ConsensusLogger.Log(
                "Election failed: majority is not available.");

            return null;
        }

        Node? newLeader = availableNodes
            .OrderByDescending(n => n.Id)
            .FirstOrDefault();

        if (newLeader == null)
            return null;

        newLeader.SetRole(NodeRole.LEADER);

        ConsensusLogger.Log(
            $"Node {newLeader.Id} elected as LEADER");

        return newLeader;
    }

    public async Task<bool> CheckHeartbeatAsync(int nodeId)
    {
        var node = _nodes.FirstOrDefault(n => n.Id == nodeId);

        if (node == null)
            throw new ArgumentException($"Node {nodeId} not found.");

        bool wasLeader = node.Role == NodeRole.LEADER;
        bool isAlive = await node.HeartbeatAsync();

        if (!isAlive)
        {
            ConsensusLogger.Log($"Heartbeat timeout: Node {nodeId} failed.");
            node.SetStatus(NodeStatus.FAILED);

            if (wasLeader)
            {
                ConsensusLogger.Log("Leader failure detected. Starting new election...");
                ElectLeader();
            }
        }

        return isAlive;
    }

    public async Task FailNodeAsync(int nodeId)
    {
        Node? node = _nodes.FirstOrDefault(n => n.Id == nodeId);

        if (node == null)
        {
            throw new ArgumentException(
                $"Node {nodeId} not found.");
        }

        if (node.Status == NodeStatus.FAILED)
        {
            ConsensusLogger.Log(
                $"Node {nodeId} is already FAILED.");
            return;
        }

        bool wasLeader = node.Role == NodeRole.LEADER;

        ConsensusLogger.Log(
            $"Simulating failure of Node {nodeId}");

        node.SetStatus(NodeStatus.FAILED);

        if (wasLeader)
        {
            ConsensusLogger.Log(
                $"Leader Node {nodeId} failed. Starting new election.");

            ElectLeader();
        }
    }

    public bool HasAtMostOneLeader()
    {
        return _nodes.Count(
            n => n.Role == NodeRole.LEADER &&
                 n.Status == NodeStatus.AVAILABLE) <= 1;
    }


    public async Task<ConsensusResult> ProposeAsync(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(
                "Proposal value cannot be empty.",
                nameof(value));
        }

        Node? leader = Leader;

        if (leader == null)
        {
            ConsensusLogger.Log(
                "Proposal rejected: no available leader.");

            return new ConsensusResult(
                value,
                0,
                0,
                Majority,
                GetAvailableNodes().Count,
                false);
        }

        var availableNodes = GetAvailableNodes();

        var proposal = new ConsensusProposal(
            leader.Id,
            value,
            DateTime.UtcNow);

        ConsensusLogger.Log(
            $"Leader Node {leader.Id} → PROPOSE {proposal.Value}");

        int yesVotes = 0;
        int noVotes = 0;

        foreach (var node in availableNodes)
        {
            if (node.Id == leader.Id)
            {
                if (node.VoteYes)
                {
                    yesVotes++;
                    ConsensusLogger.Log(
                        $"Node {node.Id} → YES (leader vote)");
                }
                else
                {
                    noVotes++;
                    ConsensusLogger.Log(
                        $"Node {node.Id} → NO (leader vote)");
                }

                continue;
            }

            await leader.SendMessageAsync(
                node.Id,
                "PROPOSE",
                proposal.Value);

            if (node.VoteYes)
            {
                yesVotes++;

                ConsensusLogger.Log(
                    $"Node {node.Id} → YES");
            }
            else
            {
                noVotes++;

                ConsensusLogger.Log(
                    $"Node {node.Id} → NO");
            }
        }

        bool achieved = yesVotes >= Majority;

        ConsensusLogger.Log($"YES = {yesVotes}");
        ConsensusLogger.Log($"NO = {noVotes}");
        ConsensusLogger.Log($"Majority = {Majority}");

        if (achieved)
        {
            ConsensusLogger.Log("CONSENSUS ACHIEVED");
        }
        else
        {
            ConsensusLogger.Log("CONSENSUS NOT ACHIEVED");
        }

        return new ConsensusResult(
            proposal.Value,
            yesVotes,
            noVotes,
            Majority,
            availableNodes.Count,
            achieved);
    }
}