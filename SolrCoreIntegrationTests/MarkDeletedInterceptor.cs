namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore.Interceptors;
    using SolrCore.Models;

    public class MarkDeletedInterceptor : ISolrWriteInterceptor
    {
        public const string DeletedName = "deleted by interceptor";

        public Task BeforeWriteAsync(IReadOnlyCollection<object> documents, SolrWriteAction action, CancellationToken cancellationToken)
        {
            if (action != SolrWriteAction.Delete)
            {
                return Task.CompletedTask;
            }

            foreach (var update in documents.OfType<ProductUpdate>())
            {
                update.Name = new Set(DeletedName);
                update.Active = new Set(false);
            }

            return Task.CompletedTask;
        }
    }
}
