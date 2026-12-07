namespace SolrCoreTests.Fakes
{
    using SolrCore.Connection;

    public class FakeSolrConnection : ISolrConnection
    {
        public List<string> Posted { get; } = new List<string>();
        public List<string> Queried { get; } = new List<string>();
        public string QueryResponse { get; set; } = string.Empty;

        public Task<bool> PostAsync(string serialized, string coreName, bool commit = true, CancellationToken cancellationToken = default)
        {
            Posted.Add(serialized);
            return Task.FromResult(true);
        }

        public Task<string> GetAsync(string query, string coreName, CancellationToken cancellationToken = default)
        {
            Queried.Add(query);
            return Task.FromResult(QueryResponse);
        }
    }
}
