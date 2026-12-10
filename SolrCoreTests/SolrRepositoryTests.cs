namespace SolrCoreTests
{
    using Fakes;
    using Models;
    using SolrCore;
    using SolrCore.Interceptors;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;
    using SolrCore.Serializer;

    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class SolrRepositoryTests
    {
        private const string TwoMatchingIds = "{\"response\":{\"numFound\":2,\"start\":0,\"docs\":[{\"id\":\"1\"},{\"id\":\"2\"}]}}";

        private readonly bool _useJsonContext;
        private FakeSolrConnection _connection = null!;

        public SolrRepositoryTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        [SetUp]
        public void Setup()
        {
            _connection = new FakeSolrConnection();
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
        public async Task DeleteAsync_WhenTypeIsNotSoftDelete_SendsDeleteById()
        {
            var repository = CreateRepository<PlainItem>();

            await repository.DeleteAsync<PlainItem>("800eb4bc-b196-45f1-af36-78dcbb4cc388");

            Assert.That(_connection.Posted.Single(), Is.EqualTo("{\"delete\":[\"800eb4bc-b196-45f1-af36-78dcbb4cc388\"]}"));
        }

        [Test]
        public async Task DeleteAsync_WithAQueryOnATypeWithoutNestedDocuments_SendsJustThatQuery()
        {
            var repository = CreateRepository<PlainItem>();

            await repository.DeleteAsync<PlainItem>(new ByField(nameof(PlainItem.Name), "name"));

            Assert.That(_connection.Posted.Single(), Is.EqualTo("{\"delete\":{\"query\":\"name_s:name\"}}"));
        }

        [Test]
        public async Task DeleteAsync_WithAQueryOnATypeWithNestedDocuments_AlsoDeletesTheChildrenOfMatchingParents()
        {
            var repository = CreateRepository<CatalogItem>();

            await repository.DeleteAsync<CatalogItem>(new ByField(nameof(CatalogItem.Name), "O'Brien"));

            Assert.That(_connection.Posted.Single(), Is.EqualTo(@"{""delete"":{""query"":""(name_s:O'Brien) OR {!child of=\""*:* -_nest_path_:*\"" v='+(name_s:O\\'Brien) +(*:* -_nest_path_:*)'}""}}"));
        }

        [Test]
        public async Task DeleteAsync_WhenQueryMatchesSoftDeleteItems_SendsActiveFalseForEachMatch()
        {
            _connection.QueryResponse = TwoMatchingIds;
            var repository = CreateRepository<SoftDeleteItem>();

            await repository.DeleteAsync<SoftDeleteItem>(new ByField(nameof(SoftDeleteItem.Name), "name"));

            Assert.Multiple(() =>
            {
                Assert.That(_connection.Queried.Single(), Does.Contain(new KeyValuePair<string, string>("q", "name_s:name")));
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

        [Test]
        public async Task AddAsync_WhenNoCommitIsGiven_CommitsWithinOneSecond()
        {
            var repository = CreateRepository<PlainItem>();

            await repository.AddAsync(new PlainItem { Id = "1" });

            Assert.That(_connection.Commits.Single().ToQueryString(), Is.EqualTo("?commitWithin=1000"));
        }

        [Test]
        public async Task AddAsync_WhenCommitIsGiven_UsesIt()
        {
            var repository = CreateRepository<PlainItem>();

            await repository.AddAsync(new PlainItem { Id = "1" }, SolrCommit.Soft);

            Assert.That(_connection.Commits.Single(), Is.SameAs(SolrCommit.Soft));
        }

        [Test]
        public async Task AddRangeAsync_WhenThereAreNoItems_SendsNothing()
        {
            var repository = CreateRepository<PlainItem>();

            await repository.AddRangeAsync(Array.Empty<PlainItem>());

            Assert.That(_connection.Posted, Is.Empty);
        }

        [Test]
        public async Task GetAsync_WhenResultTypeIsNotTheEntity_StillTranslatesFieldNames()
        {
            var repository = CreateRepository<PlainItem>();

            await repository.GetAsync<IdResponse<string>>(new QueryBuilder(new Q(new ByField(nameof(PlainItem.Name), "name"))));

            Assert.That(_connection.Queried.Single(), Does.Contain(new KeyValuePair<string, string>("q", "name_s:name")));
        }

        [Test]
        public async Task AddAsync_WhenRepositoryHasItsOwnDefaultCommit_UsesIt()
        {
            var repository = CreateRepository<PlainItem>(options: new SolrRepositoryOptions { CoreName = "items", DefaultCommit = SolrCommit.Hard });

            await repository.AddAsync(new PlainItem { Id = "1" });

            Assert.That(_connection.Commits.Single(), Is.SameAs(SolrCommit.Hard));
        }

        private SolrRepository<string, TEntity> CreateRepository<TEntity>(ISolrWriteInterceptor? interceptor = null, SolrRepositoryOptions? options = null) where TEntity : class
        {
            return new SolrRepository<string, TEntity>(
                options ?? new SolrRepositoryOptions { CoreName = "items" },
                _connection,
                CreateSerializer(),
                interceptor ?? new DoNothingSolrWriteInterceptor());
        }

        private SolrSerializer CreateSerializer()
        {
#if NET9_0_OR_GREATER
            return _useJsonContext ? new SolrSerializer(TestJsonContext.Default) : new SolrSerializer();
#else
            return new SolrSerializer();
#endif
        }
    }
}
