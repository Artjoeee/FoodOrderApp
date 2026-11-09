namespace Server.Consensus;

public sealed record ConsensusProposal(
    int LeaderId,
    string Value,
    DateTime Timestamp
);