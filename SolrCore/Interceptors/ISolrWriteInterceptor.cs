namespace SolrCore.Interceptors
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>Runs before every add, update and delete, for example to fill in created and updated values. Register one with <see cref="SolrCoreBuilder.UseWriteInterceptor{TInterceptor}"/>.</summary>
    public interface ISolrWriteInterceptor
    {
        /// <summary>Runs before documents are sent to Solr. Changes made to the documents are sent.</summary>
        /// <param name="documents">The documents, updates or delete updates about to be sent.</param>
        /// <param name="action">Whether they're being added, updated or deleted.</param>
        /// <param name="cancellationToken">Cancels the write.</param>
        /// <returns>A task that completes when the documents are ready to send.</returns>
        Task BeforeWriteAsync(IReadOnlyCollection<object> documents, SolrWriteAction action, CancellationToken cancellationToken);
    }
}
