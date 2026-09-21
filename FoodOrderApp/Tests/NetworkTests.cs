using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Tests;

public class NetworkTests
{
    [Fact]
    public async Task ServerUnavailable_ThrowsSocketException()
    {
        using TcpClient client = new();

        await Assert.ThrowsAsync<SocketException>(async () =>
        {
            await client.ConnectAsync("127.0.0.1", 5999);
        });
    }
}