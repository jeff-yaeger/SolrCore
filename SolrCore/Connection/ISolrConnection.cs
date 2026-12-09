namespace SolrCore.Connection
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>Sends requests to one Solr server. Repositories use it, and you can replace it to test them without Solr.</summary>
    public interface ISolrConnection
    {
        /// <summary>Posts JSON to a core's update handler.</summary>
        /// <param name="body">The JSON to post.</param>
        /// <param name="coreName">The core to post to.</param>
        /// <param name="commit">When Solr makes the change searchable.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task PostAsync(string body, string coreName, SolrCommit commit, CancellationToken cancellationToken = default);
        /// <summary>Sends a search to a core's select handler.</summary>
        /// <param name="parameters">The search parameters.</param>
        /// <param name="coreName">The core to search.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>Solr's JSON response.</returns>
        /// <exception cref="SolrException">Solr rejected the request, or didn't answer with JSON.</exception>
        Task<string> QueryAsync(IReadOnlyList<KeyValuePair<string, string>> parameters, string coreName, CancellationToken cancellationToken = default);
    }
}
