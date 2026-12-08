namespace SolrCore.Interceptors
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    public sealed class DoNothingSolrWriteInterceptor : ISolrWriteInterceptor
    {
        public Task BeforeWriteAsync(IReadOnlyCollection<object> documents, SolrWriteAction action, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
