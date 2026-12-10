namespace SolrCoreTests
{
    using System.Net;
    using Fakes;
    using Microsoft.Extensions.Configuration;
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

        [Test]
        public async Task GetAsync_WhenNeitherTheQueryNorTheSettingsGiveRows_AsksForTen()
        {
            using var provider = CreateServicesWithRows(serverRows: null, repositoryRows: null);

            await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(new QueryBuilder());

            Assert.That(_primaryHandler.Requests.Single().Content, Does.Contain("rows=10&"));
        }

        [Test]
        public async Task GetAsync_WhenDefaultRowsComeFromAppSettings_UsesThem()
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Solr:BaseAddress"] = "http://primary:8983/",
                    ["Solr:DefaultRows"] = "250"
                })
                .Build();
            var services = new ServiceCollection();
            services.AddSolrCore(options => configuration.GetSection("Solr").Bind(options))
                .AddSolrRepository<string, PlainItem>("items")
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => _primaryHandler);
            using var provider = services.BuildServiceProvider();

            await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(new QueryBuilder());

            Assert.That(_primaryHandler.Requests.Single().Content, Does.Contain("rows=250&"));
        }

        [Test]
        public async Task GetAsync_WhenTheRepositorySetsDefaultRows_OverridesTheServer()
        {
            using var provider = CreateServicesWithRows(serverRows: 250, repositoryRows: 40);

            await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(new QueryBuilder());

            Assert.That(_primaryHandler.Requests.Single().Content, Does.Contain("rows=40&"));
        }

        [Test]
        public async Task GetAsync_WhenTheQueryGivesRows_OverridesEverySetting()
        {
            using var provider = CreateServicesWithRows(serverRows: 250, repositoryRows: 40);

            await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(new QueryBuilder(new Rows(3)));

            Assert.That(_primaryHandler.Requests.Single().Content, Does.Contain("rows=3&"));
        }

        [Test]
        public void AddSolrCore_WhenDefaultRowsIsBelowOne_Throws()
        {
            Assert.Multiple(() =>
            {
                Assert.Throws<ArgumentException>(() => CreateServicesWithRows(serverRows: 0, repositoryRows: null));
                Assert.Throws<ArgumentException>(() => CreateServicesWithRows(serverRows: null, repositoryRows: 0));
            });
        }

        private ServiceProvider CreateServicesWithRows(int? serverRows, int? repositoryRows)
        {
            var services = new ServiceCollection();
            services.AddSolrCore(options =>
                {
                    options.BaseAddress = new Uri("http://primary:8983/");
                    if (serverRows.HasValue)
                    {
                        options.DefaultRows = serverRows.Value;
                    }
                })
                .AddSolrRepository<string, PlainItem>(options =>
                {
                    options.CoreName = "items";
                    options.DefaultRows = repositoryRows;
                })
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => _primaryHandler);
            return services.BuildServiceProvider();
        }

        [Test]
        public async Task GetAsync_WhenSolrCloudPutsTheShardsMessageInDetails_AddsItAfterTheShard()
        {
            // Solr 10.1 SolrCloud's answer to collapsing on a double field.
            _primaryHandler.StatusCode = HttpStatusCode.BadRequest;
            _primaryHandler.ResponseContent = """
                {"responseHeader":{"zkConnected":true,"status":400,"QTime":15},
                 "error":{"errorClass":"org.apache.solr.client.solrj.RemoteSolrException",
                  "msg":"Error from server at http://172.29.0.3:8983/solr/items_shard1_replica_n2/select",
                  "details":[{"remoteHost":"http://172.29.0.3:8983/solr/items_shard1_replica_n2/select",
                   "remoteError":{"errorClass":"org.apache.solr.common.SolrException","msg":"Collapsing field should be of either String, Int or Float type","code":400}}],
                  "code":400}}
                """;
            var repository = CreateRepository();

            var exception = (await Assert.ThrowsAsync<SolrException>(() => repository.GetAsync(new QueryBuilder())))!;

            Assert.That(exception.SolrMessage, Is.EqualTo("Error from server at http://172.29.0.3:8983/solr/items_shard1_replica_n2/select: Collapsing field should be of either String, Int or Float type"));
        }

        [Test]
        public async Task GetAsync_WhenSeveralShardsFail_AddsEachDifferentMessageOnce()
        {
            _primaryHandler.StatusCode = HttpStatusCode.BadRequest;
            _primaryHandler.ResponseContent = """
                {"error":{"msg":"Error from server at shard1",
                  "details":[
                   {"remoteError":{"msg":"undefined field nope","code":400}},
                   {"remoteError":{"msg":"undefined field nope","code":400}},
                   {"remoteError":{"msg":"Error from server at replica2","details":[{"remoteError":{"msg":"can't parse","code":400}}],"code":400}},
                   {"remoteHost":"shard4"},
                   "not an object"],
                  "code":400}}
                """;
            var repository = CreateRepository();

            var exception = (await Assert.ThrowsAsync<SolrException>(() => repository.GetAsync(new QueryBuilder())))!;

            Assert.That(exception.SolrMessage, Is.EqualTo("Error from server at shard1: undefined field nope; Error from server at replica2: can't parse"));
        }

        [Test]
        public async Task GetAsync_WhenTheMessageAlreadyHasTheShardsMessage_DoesNotRepeatIt()
        {
            _primaryHandler.StatusCode = HttpStatusCode.InternalServerError;
            _primaryHandler.ResponseContent = """
                {"error":{"msg":"Error from server at shard1: suggester was not built",
                  "details":[{"remoteError":{"msg":"suggester was not built","code":500}}],
                  "code":500}}
                """;
            var repository = CreateRepository();

            var exception = (await Assert.ThrowsAsync<SolrException>(() => repository.GetAsync(new QueryBuilder())))!;

            Assert.That(exception.SolrMessage, Is.EqualTo("Error from server at shard1: suggester was not built"));
        }

        [Test]
        public async Task GetAsync_WhenTheErrorMessageIsntText_ReadsTheResponseAsText()
        {
            _primaryHandler.StatusCode = HttpStatusCode.BadRequest;
            _primaryHandler.ResponseContent = "{\"error\":{\"msg\":42}}";
            var repository = CreateRepository();

            var exception = (await Assert.ThrowsAsync<SolrException>(() => repository.GetAsync(new QueryBuilder())))!;

            Assert.That(exception.SolrMessage, Is.EqualTo("{\"error\":{\"msg\":42}}"));
        }

        [Test]
        public async Task GetAsync_WhenAProxyReturnsAnHtmlErrorPage_ThrowsSolrExceptionWithTheReadableTitle()
        {
            _primaryHandler.StatusCode = HttpStatusCode.BadGateway;
            _primaryHandler.ResponseContent = "<html><head><title>502 Bad Gateway</title></head><body><center><h1>502 Bad Gateway</h1></center><hr><center>nginx</center></body></html>";
            using var provider = CreateServicesWithRows(serverRows: null, repositoryRows: null);

            var exception = await Assert.ThrowsAsync<SolrException>(() => provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(new QueryBuilder()));

            Assert.Multiple(() =>
            {
                Assert.That(exception?.StatusCode, Is.EqualTo(HttpStatusCode.BadGateway));
                Assert.That(exception?.SolrMessage, Is.EqualTo("502 Bad Gateway"));
            });
        }

        [Test]
        public async Task GetAsync_WhenTheResponseIsOkButNotJson_ThrowsSolrExceptionThatSaysSo()
        {
            _primaryHandler.StatusCode = HttpStatusCode.OK;
            _primaryHandler.ResponseContent = "<html><head><title>Sign in</title></head><body>Please sign in</body></html>";
            using var provider = CreateServicesWithRows(serverRows: null, repositoryRows: null);

            var exception = await Assert.ThrowsAsync<SolrException>(() => provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(new QueryBuilder()));

            Assert.Multiple(() =>
            {
                Assert.That(exception?.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(exception?.SolrMessage, Does.Contain("not JSON").And.Contain("Sign in"));
            });
        }

        [Test]
        public async Task GetAsync_WhenItIsTheFirstUseOfASoftDeleteType_StillLeavesOutDeletedDocuments()
        {
            _primaryHandler.ResponseContent = "{\"response\":{\"numFound\":0,\"start\":0,\"docs\":[]}}";
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://primary:8983/"))
                .AddSolrRepository<string, NeverCreatedSoftDeleteItem>("items")
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => _primaryHandler);
            using var provider = services.BuildServiceProvider();

            await provider.GetRequiredService<ISolrRepository<string, NeverCreatedSoftDeleteItem>>().GetAsync(new QueryBuilder());

            Assert.That(_primaryHandler.Requests.Single().Content, Does.Contain("fq=active_b%3Atrue"));
        }
    }
}
