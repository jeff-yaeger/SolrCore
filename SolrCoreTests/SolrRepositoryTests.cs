namespace SolrCoreTests
{
    using Fakes;
    using Models;
    using SolrCore.Interceptors;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.Repository;
    using SolrCore.Serializer;

    public class SolrRepositoryTests
    {
        private const string TwoMatchingIds = "{\"response\":{\"numFound\":2,\"start\":0,\"docs\":[{\"id\":\"1\"},{\"id\":\"2\"}]}}";

        private FakeSolrConnection _connection = null!;

        [SetUp]
        public void Setup()
        {
            _connection = new FakeSolrConnection();
            SolrRepository<string, SoftDeleteItem>.SetCoreName("items");
            SolrRepository<string, SoftDeleteItem>.SetOverwriteProtection(false);
            SolrRepository<string, PlainItem>.SetCoreName("items");
            SolrRepository<string, PlainItem>.SetOverwriteProtection(false);
        }

        [Test]
        public async Task AddAsync_WhenEntityIsSoftDelete_SendsActiveTrue()
        {
            var repository = CreateRepository<SoftDeleteItem>();

            await repository.AddAsync(new SoftDeleteItem { Id = "1", Name = "name" });

            Assert.That(_connection.Posted.Single(), Is.EqualTo("[{\"id\":\"1\",\"name_s\":\"name\",\"active_b\":true}]"));
        }

        [Test]
        public async Task AddRangeAsync_WhenItemsAreDeferred_SendsTheDocumentsTheInterceptorChanged()
        {
            var interceptor = new RecordingWriteInterceptor((document, _) => ((PlainItem)document).Name = "intercepted");
            var repository = CreateRepository<PlainItem>(interceptor);
            var deferredItems = Enumerable.Range(1, 2).Select(number => new PlainItem { Id = number.ToString() });

            await repository.AddRangeAsync(deferredItems);

            Assert.That(_connection.Posted.Single(), Is.EqualTo("[{\"id\":\"1\",\"name_s\":\"intercepted\"},{\"id\":\"2\",\"name_s\":\"intercepted\"}]"));
        }

        [Test]
        public async Task UpdateAsync_WhenCalled_RunsInterceptorAsUpdate()
        {
            var interceptor = new RecordingWriteInterceptor();
            var repository = CreateRepository<PlainItem>(interceptor);

            await repository.UpdateAsync(new SoftDeleteItemUpdate { Id = "1", LastUpdatedUserId = new Set("user") });

            Assert.Multiple(() =>
            {
                Assert.That(interceptor.Actions, Is.EqualTo(new[] { SolrWriteAction.Update }));
                Assert.That(_connection.Posted.Single(), Is.EqualTo("[{\"id\":\"1\",\"lastUpdatedUserId_s\":{\"set\":\"user\"}}]"));
            });
        }

        [Test]
        public async Task DeleteAsync_WhenTypeIsSoftDelete_SendsActiveFalseAsAtomicUpdate()
        {
            var repository = CreateRepository<SoftDeleteItem>();

            await repository.DeleteAsync<SoftDeleteItem>("1");

            Assert.That(_connection.Posted.Single(), Is.EqualTo("[{\"id\":\"1\",\"active_b\":{\"set\":false}}]"));
        }

        [Test]
        public async Task DeleteAsync_WhenTypeIsDeleteAsUpdate_SendsTheUpdateTheInterceptorBuilt()
        {
            var interceptor = new RecordingWriteInterceptor((document, action) =>
            {
                if (action == SolrWriteAction.Delete && document is SoftDeleteItemUpdate update)
                {
                    update.Active = new Set(false);
                    update.LastUpdatedUserId = new Set("user");
                }
            });
            var repository = CreateRepository<SoftDeleteItem>(interceptor);

            await repository.DeleteAsync<SoftDeleteItemUpdate>("1");

            Assert.Multiple(() =>
            {
                Assert.That(interceptor.Actions, Is.EqualTo(new[] { SolrWriteAction.Delete }));
                Assert.That(_connection.Posted.Single(), Is.EqualTo("[{\"id\":\"1\",\"active_b\":{\"set\":false},\"lastUpdatedUserId_s\":{\"set\":\"user\"}}]"));
            });
        }

        [Test]
        public async Task DeleteAsync_WhenTypeIsNotSoftDelete_SendsDeleteQuery()
        {
            var repository = CreateRepository<PlainItem>();

            await repository.DeleteAsync<PlainItem>("800eb4bc-b196-45f1-af36-78dcbb4cc388");

            Assert.That(_connection.Posted.Single(), Is.EqualTo("{\"delete\":{\"query\":\"id:\\\"800eb4bc-b196-45f1-af36-78dcbb4cc388\\\"\"}}"));
        }

        [Test]
        public async Task DeleteAsync_WhenQueryMatchesSoftDeleteItems_SendsActiveFalseForEachMatch()
        {
            _connection.QueryResponse = TwoMatchingIds;
            var repository = CreateRepository<SoftDeleteItem>();

            await repository.DeleteAsync<SoftDeleteItem>(new ByField(nameof(SoftDeleteItem.Name), "name"));

            Assert.Multiple(() =>
            {
                Assert.That(_connection.Queried.Single(), Does.StartWith("?fl=id&q=name_s:name&"));
                Assert.That(_connection.Posted.Single(), Is.EqualTo("[{\"id\":\"1\",\"active_b\":{\"set\":false}},{\"id\":\"2\",\"active_b\":{\"set\":false}}]"));
            });
        }

        [Test]
        public async Task DeleteAllAsync_WhenTypeIsNotSoftDelete_DeletesEverything()
        {
            var repository = CreateRepository<PlainItem>();

            await repository.DeleteAllAsync<PlainItem>();

            Assert.That(_connection.Posted.Single(), Is.EqualTo("{\"delete\":{\"query\":\"*:*\"}}"));
        }

        private SolrRepository<string, TEntity> CreateRepository<TEntity>(ISolrWriteInterceptor? interceptor = null) where TEntity : class
        {
            return new SolrRepository<string, TEntity>(_connection, new SolrSerializer(), interceptor ?? new DoNothingSolrWriteInterceptor());
        }
    }
}
