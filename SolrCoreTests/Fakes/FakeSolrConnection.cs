namespace SolrCoreTests.Fakes
{
    using SolrCore;
    using SolrCore.Connection;

    public class FakeSolrConnection : ISolrConnection
    {
        public List<string> Posted { get; } = new List<string>();
        public List<SolrCommit> Commits { get; } = new List<SolrCommit>();
        public List<IReadOnlyList<KeyValuePair<string, string>>> Queried { get; } = new List<IReadOnlyList<KeyValuePair<string, string>>>();
        public string QueryResponse { get; set; } = "{}";

        public Task PostAsync(string body, string coreName, SolrCommit commit, CancellationToken cancellationToken = default)
        {
            Posted.Add(body);
            Commits.Add(commit);
            return Task.CompletedTask;
        }

        public Task<string> QueryAsync(IReadOnlyList<KeyValuePair<string, string>> parameters, string coreName, CancellationToken cancellationToken = default)
        {
            Queried.Add(parameters);
            return Task.FromResult(QueryResponse);
        }
    }
}
