using Server.Consensus;

namespace Tests;

public class ConsensusTests
{
    [Fact]
    public void Cluster_ShouldCreateFiveAvailableNodes()
    {
        var cluster = new ConsensusCluster(5);

        Assert.Equal(5, cluster.Nodes.Count);
        Assert.All(cluster.Nodes, node =>
            Assert.Equal(NodeStatus.AVAILABLE, node.Status));
    }

    [Fact]
    public void ElectLeader_ShouldSelectNodeWithHighestId()
    {
        var cluster = new ConsensusCluster(5);

        var leader = cluster.ElectLeader();

        Assert.NotNull(leader);
        Assert.Equal(5, leader!.Id);
        Assert.Equal(NodeRole.LEADER, leader.Role);
    }

    [Fact]
    public async Task FailLeader_ShouldElectNewLeader()
    {
        var cluster = new ConsensusCluster(5);

        cluster.ElectLeader();
        await cluster.FailNodeAsync(5);

        Assert.NotNull(cluster.Leader);
        Assert.Equal(4, cluster.Leader!.Id);
        Assert.Equal(NodeStatus.FAILED,
            cluster.Nodes.First(n => n.Id == 5).Status);
    }

    [Fact]
    public async Task ThreeAvailableNodes_ShouldReachConsensus()
    {
        var cluster = new ConsensusCluster(5);

        await cluster.FailNodeAsync(5);
        await cluster.FailNodeAsync(4);

        cluster.ElectLeader();

        var result = await cluster.ProposeAsync("OrderStatus=Confirmed");

        Assert.True(result.ConsensusAchieved);
        Assert.Equal(3, result.Majority);
        Assert.Equal(3, result.AvailableNodes);
    }

    [Fact]
    public async Task TwoAvailableNodes_ShouldNotReachConsensus()
    {
        var cluster = new ConsensusCluster(5);

        await cluster.FailNodeAsync(5);
        await cluster.FailNodeAsync(4);
        await cluster.FailNodeAsync(3);

        var result = await cluster.ProposeAsync("OrderStatus=Confirmed");

        Assert.False(result.ConsensusAchieved);
        Assert.Equal(3, result.Majority);
        Assert.Equal(2, result.AvailableNodes);
    }

    [Fact]
    public async Task OneNoVote_ShouldStillReachConsensusWithFourYesVotes()
    {
        var cluster = new ConsensusCluster(5);

        cluster.ElectLeader();

        var node = cluster.Nodes.First(n => n.Id == 4);
        node.VoteYes = false;

        var result = await cluster.ProposeAsync("OrderStatus=Confirmed");

        Assert.True(result.ConsensusAchieved);
        Assert.Equal(4, result.YesVotes);
        Assert.Equal(1, result.NoVotes);
    }

    [Fact]
    public async Task FailedNode_ShouldNotRespondToHeartbeat()
    {
        var cluster = new ConsensusCluster(5);

        await cluster.FailNodeAsync(5);

        bool alive = await cluster.CheckHeartbeatAsync(5);

        Assert.False(alive);
    }

    [Fact]
    public void Cluster_ShouldNeverHaveMoreThanOneLeader()
    {
        var cluster = new ConsensusCluster(5);

        cluster.ElectLeader();

        Assert.True(cluster.HasAtMostOneLeader());
    }
}