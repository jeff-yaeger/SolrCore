namespace SolrCore.Interceptors
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>The interceptor used when none is registered. It leaves documents as they are.</summary>
    public sealed class DoNothingSolrWriteInterceptor : ISolrWriteInterceptor
    {
        /// <inheritdoc />
        public Task BeforeWriteAsync(IReadOnlyCollection<object> documents, SolrWriteAction action, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
