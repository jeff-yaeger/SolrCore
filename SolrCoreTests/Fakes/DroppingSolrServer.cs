namespace SolrCoreTests.Fakes
{
    using System.Net;
    using System.Net.Sockets;
    using System.Text;

    public sealed class DroppingSolrServer : IDisposable
    {
        private const string SolrResponse = "{\"responseHeader\":{\"status\":0},\"response\":{\"numFound\":0,\"start\":0,\"docs\":[]}}";

        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _stopping = new();
        private int _connectionsToDrop;

        public DroppingSolrServer(int connectionsToDrop)
        {
            _connectionsToDrop = connectionsToDrop;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            _ = AcceptConnectionsAsync();
        }

        public Uri Address => new($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/");

        public void Dispose()
        {
            _stopping.Cancel();
            _listener.Stop();
            _stopping.Dispose();
        }

        private async Task AcceptConnectionsAsync()
        {
            try
            {
                while (!_stopping.IsCancellationRequested)
                {
                    var connection = await _listener.AcceptTcpClientAsync(_stopping.Token);
                    _ = HandleConnectionAsync(connection);
                }
            }
            catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
            {
            }
        }

        private async Task HandleConnectionAsync(TcpClient connection)
        {
            using (connection)
            {
                var stream = connection.GetStream();
                await ReadRequestHeadersAsync(stream);

                if (Interlocked.Decrement(ref _connectionsToDrop) >= 0)
                {
                    connection.Client.LingerState = new LingerOption(true, 0);
                    return;
                }

                var body = Encoding.UTF8.GetBytes(SolrResponse);
                var headers = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(headers);
                await stream.WriteAsync(body);
            }
        }

        private static async Task ReadRequestHeadersAsync(NetworkStream stream)
        {
            var received = new StringBuilder();
            var buffer = new byte[4096];
            while (!received.ToString().Contains("\r\n\r\n"))
            {
                var count = await stream.ReadAsync(buffer);
                if (count == 0)
                {
                    return;
                }

                received.Append(Encoding.ASCII.GetString(buffer, 0, count));
            }
        }
    }
}
