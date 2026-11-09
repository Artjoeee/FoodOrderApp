namespace Server.Consensus;

public static class ConsensusLogger
{
    private static readonly object _lock = new();

    public static void Log(string message)
    {
        lock (_lock)
        {
            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss.fff}] {message}");
        }
    }
}