namespace SolrCoreTests.Fakes
{
    using SolrCore.Interceptors;

    public class RecordingWriteInterceptor : ISolrWriteInterceptor
    {
        private readonly Action<object, SolrWriteAction> _change;

        public RecordingWriteInterceptor(Action<object, SolrWriteAction>? change = null)
        {
            _change = change ?? ((_, _) => { });
        }

        public List<SolrWriteAction> Actions { get; } = new List<SolrWriteAction>();

        public Task BeforeWriteAsync(IReadOnlyCollection<object> documents, SolrWriteAction action, CancellationToken cancellationToken)
        {
            Actions.Add(action);
            foreach (var document in documents)
            {
                _change(document, action);
            }

            return Task.CompletedTask;
        }
    }
}
