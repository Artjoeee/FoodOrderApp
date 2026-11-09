namespace Server.Consensus;

public sealed record NodeMessage(
    int SenderId,
    int ReceiverId,
    string MessageType,
    string Content,
    DateTime Timestamp
);