namespace SolrCore.Connection
{
    using System;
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

        /// <summary>
        /// Sends a request to another of a core's request handlers, like /suggest for Solr's suggester. <see cref="SolrConnection"/> sends to any handler.
        /// A connection of your own only sends searches to select until it implements this.
        /// </summary>
        /// <param name="parameters">The request parameters.</param>
        /// <param name="coreName">The core to send it to.</param>
        /// <param name="handlerName">The handler's name without the slash, like <c>suggest</c>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>Solr's JSON response.</returns>
        /// <exception cref="SolrException">Solr rejected the request, or didn't answer with JSON.</exception>
        /// <exception cref="NotSupportedException">The connection doesn't implement this method, and the handler isn't select.</exception>
        Task<string> QueryAsync(IReadOnlyList<KeyValuePair<string, string>> parameters, string coreName, string handlerName, CancellationToken cancellationToken = default)
        {
            // It came in 11.6.0 with a body, so connections written for earlier versions still build and can still search.
            if (handlerName == "select")
            {
                return QueryAsync(parameters, coreName, cancellationToken);
            }

            throw new NotSupportedException($"{GetType().Name} only sends searches to Solr's select handler. Implement QueryAsync with a handler name to send requests to {handlerName}.");
        }
    }
}
