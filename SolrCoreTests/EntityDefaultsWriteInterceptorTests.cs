namespace SolrCoreTests
{
    using EntityDefaults;
    using Fakes;
    using SolrCore.EntityDefaults;
    using SolrCore.Interceptors;

    public class EntityDefaultsWriteInterceptorTests
    {
        [TestCase(SolrWriteAction.Add, TransactionState.Add)]
        [TestCase(SolrWriteAction.Update, TransactionState.Update)]
        [TestCase(SolrWriteAction.Delete, TransactionState.Delete)]
        public async Task BeforeWriteAsync_WhenCalled_PassesEveryDocumentToTheEntitySetter(SolrWriteAction action, TransactionState expectedState)
        {
            var entitySetter = new RecordingEntitySetter();
            var interceptor = new EntityDefaultsWriteInterceptor(entitySetter);
            var documents = new object[] { new object(), new object() };

            await interceptor.BeforeWriteAsync(documents, action, CancellationToken.None);

            Assert.Multiple(() =>
            {
                Assert.That(entitySetter.Transactions.Select(transaction => transaction.Entity), Is.EqualTo(documents));
                Assert.That(entitySetter.Transactions.Select(transaction => transaction.State), Is.All.EqualTo(expectedState));
            });
        }
    }
}
