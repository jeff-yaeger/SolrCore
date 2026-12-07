namespace SolrCoreTests
{
    using System.Net;
    using Fakes;
    using Microsoft.Extensions.DependencyInjection;
    using Models;
    using SolrCore;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    public class SolrCoreBuilderTests
    {
        private RecordingHttpMessageHandler _primaryHandler = null!;
        private RecordingHttpMessageHandler _archiveHandler = null!;

        [SetUp]
        public void Setup()
        {
            _primaryHandler = new RecordingHttpMessageHandler();
            _archiveHandler = new RecordingHttpMessageHandler();
        }

        [TearDown]
        public void TearDown()
        {
            _primaryHandler.Dispose();
            _archiveHandler.Dispose();
        }

        [Test]
        public async Task AddAsync_WhenTwoServersAreRegistered_SendsEachRepositoryToItsOwnServer()
        {
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://primary:8983"))
                .AddSolrRepository<string, PlainItem>("items")
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => _primaryHandler);
            services.AddSolrCore("archive", options => options.BaseAddress = new Uri("http://archive:8983/"))
                .AddSolrRepository<string, SoftDeleteItem>(options =>
                {
                    options.CoreName = "old_items";
                    options.DefaultCommit = SolrCommit.Soft;
                })
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => _archiveHandler);
            using var provider = services.BuildServiceProvider();

            await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().AddAsync(new PlainItem { Id = "1" });
            await provider.GetRequiredService<ISolrRepository<string, SoftDeleteItem>>().AddAsync(new SoftDeleteItem { Id = "2" });

            Assert.Multiple(() =>
            {
                Assert.That(_primaryHandler.Requests.Single().Uri, Is.EqualTo(new Uri("http://primary:8983/solr/items/update?commitWithin=1000")));
                Assert.That(_archiveHandler.Requests.Single().Uri, Is.EqualTo(new Uri("http://archive:8983/solr/old_items/update?softCommit=true")));
            });
        }

        [Test]
        public async Task AddSolrRepository_WithServiceKey_RegistersASecondCoreForTheSameType()
        {
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://primary:8983/"))
                .AddSolrRepository<string, PlainItem>("items")
                .AddSolrRepository<string, PlainItem>("archive", options => options.CoreName = "items_archive")
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => _primaryHandler);
            using var provider = services.BuildServiceProvider();

            await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().AddAsync(new PlainItem { Id = "1" });
            await provider.GetRequiredKeyedService<ISolrRepository<string, PlainItem>>("archive").AddAsync(new PlainItem { Id = "2" });

            Assert.That(_primaryHandler.Requests.Select(request => request.Uri.AbsolutePath), Is.EqualTo(new[]
            {
                "/solr/items/update",
                "/solr/items_archive/update"
            }));
        }

        [Test]
        public async Task AddSolrCore_WhenBaseAddressHasAPath_KeepsThePath()
        {
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri("https://example.com/search"))
                .AddSolrRepository<string, PlainItem>("items")
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => _primaryHandler);
            using var provider = services.BuildServiceProvider();

            await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().AddAsync(new PlainItem { Id = "1" });

            Assert.That(_primaryHandler.Requests.Single().Uri.AbsolutePath, Is.EqualTo("/search/solr/items/update"));
        }

        [Test]
        public async Task GetAsync_WhenCalled_PostsAFormEncodedQuery()
        {
            _primaryHandler.ResponseContent = "{\"response\":{\"numFound\":0,\"start\":0,\"docs\":[]}}";
            var repository = CreateRepository();

            await repository.GetAsync(new QueryBuilder(new Q(new ByField(nameof(PlainItem.Name), "a&b c"))));

            var request = _primaryHandler.Requests.Single();
            Assert.Multiple(() =>
            {
                Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
                Assert.That(request.Uri.AbsolutePath, Is.EqualTo("/solr/items/select"));
                Assert.That(request.Content, Does.Contain("q=name_s%3Aa%5C%26b%5C+c"));
            });
        }

        [Test]
        public async Task GetAsync_WhenSolrReturnsAnError_ThrowsSolrExceptionWithSolrsMessage()
        {
            _primaryHandler.StatusCode = HttpStatusCode.BadRequest;
            _primaryHandler.ResponseContent = "{\"error\":{\"msg\":\"undefined field nope\",\"code\":400}}";
            var repository = CreateRepository();

            var exception = (await Assert.ThrowsAsync<SolrException>(() => repository.GetAsync(new QueryBuilder())))!;

            Assert.Multiple(() =>
            {
                Assert.That(exception.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(exception.SolrMessage, Is.EqualTo("undefined field nope"));
                Assert.That(exception.RequestPath, Is.EqualTo("solr/items/select"));
            });
        }

        [Test]
        public void AddSolrRepository_WhenTheSameTypeIsRegisteredTwiceWithoutAKey_Throws()
        {
            var builder = new ServiceCollection().AddSolrCore(options => options.BaseAddress = new Uri("http://primary:8983/"))
                .AddSolrRepository<string, PlainItem>("items");

            Assert.Throws<InvalidOperationException>(() => builder.AddSolrRepository<string, PlainItem>("other_items"));
        }

        [Test]
        public void AddSolrRepository_WhenCoreNameIsMissing_Throws()
        {
            var builder = new ServiceCollection().AddSolrCore(options => options.BaseAddress = new Uri("http://primary:8983/"));

            Assert.Throws<ArgumentException>(() => builder.AddSolrRepository<string, PlainItem>(options => options.UseOverwriteProtection = true));
        }

        [Test]
        public void AddSolrCore_WhenBaseAddressIsMissing_Throws()
        {
            Assert.Throws<ArgumentException>(() => new ServiceCollection().AddSolrCore(options => options.Timeout = TimeSpan.FromSeconds(5)));
        }

        [Test]
        public void AddSolrCore_WhenServerNameIsUsedTwice_Throws()
        {
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://primary:8983/"));

            Assert.Throws<InvalidOperationException>(() => services.AddSolrCore(options => options.BaseAddress = new Uri("http://other:8983/")));
        }

        private ISolrRepository<string, PlainItem> CreateRepository()
        {
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://primary:8983/"))
                .AddSolrRepository<string, PlainItem>("items")
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => _primaryHandler);

            return services.BuildServiceProvider().GetRequiredService<ISolrRepository<string, PlainItem>>();
        }
    }
}
