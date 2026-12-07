namespace SolrCore.Interceptors
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    public interface ISolrWriteInterceptor
    {
        Task BeforeWriteAsync(IReadOnlyCollection<object> documents, SolrWriteAction action, CancellationToken cancellationToken);
    }
}
