namespace SolrCoreTests.Fakes
{
    using System.Net;
    using System.Net.Sockets;

    public sealed class SilentSolrServer : IDisposable
    {
        private readonly List<TcpClient> _connections = new();
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _stopping = new();

        public SilentSolrServer()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            _ = AcceptConnectionsAsync();
        }

        public Uri Address => new($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/");

        public int ConnectionCount
        {
            get
            {
                lock (_connections)
                {
                    return _connections.Count;
                }
            }
        }

        public void Dispose()
        {
            _stopping.Cancel();
            _listener.Stop();
            lock (_connections)
            {
                foreach (var connection in _connections)
                {
                    connection.Dispose();
                }
            }

            _stopping.Dispose();
        }

        private async Task AcceptConnectionsAsync()
        {
            try
            {
                while (!_stopping.IsCancellationRequested)
                {
                    var connection = await _listener.AcceptTcpClientAsync(_stopping.Token);
                    lock (_connections)
                    {
                        _connections.Add(connection);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (SocketException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }
}
