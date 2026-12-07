namespace SolrCore.Connection
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    public interface ISolrConnection
    {
        Task PostAsync(string body, string coreName, SolrCommit commit, CancellationToken cancellationToken = default);
        Task<string> QueryAsync(IReadOnlyList<KeyValuePair<string, string>> parameters, string coreName, CancellationToken cancellationToken = default);
    }
}
