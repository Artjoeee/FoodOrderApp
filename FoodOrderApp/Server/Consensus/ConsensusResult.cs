namespace Server.Consensus;

public sealed record ConsensusResult(
    string ProposedValue,
    int YesVotes,
    int NoVotes,
    int Majority,
    int AvailableNodes,
    bool ConsensusAchieved
);