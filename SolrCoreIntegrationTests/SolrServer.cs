namespace SolrCoreIntegrationTests
{
    using Microsoft.Extensions.DependencyInjection;
    using Models;
    using SolrCore;
    using SolrCore.Repository;

    [SetUpFixture]
    public class SolrServer
    {
        public const string CoreName = "solrcore_tests";
        public const string ArchiveCoreName = "solrcore_tests_archive";
        public const string ArchiveKey = "archive";

        private static ServiceProvider? _services;
        private static ServiceProvider? _jsonContextServices;

        public static Uri Address { get; } = new Uri(Environment.GetEnvironmentVariable("SOLRCORE_SOLR_URL") ?? "http://localhost:8983/");

        public static ISolrRepository<string, Product> Products => GetRepository<Product>();
        public static ISolrRepository<string, Product> ArchivedProducts => GetArchiveRepository<Product>();
        public static ISolrRepository<string, Note> Notes => GetRepository<Note>();
        public static ISolrRepository<string, MissingCoreDocument> MissingCore => GetRepository<MissingCoreDocument>();
        public static ISolrRepository<string, Ticket> Tickets => GetRepository<Ticket>();

        public static bool IsSolrCloud { get; private set; }

        [OneTimeSetUp]
        public async Task StartAsync()
        {
            await WaitForSolrAsync(new Uri(Address, $"solr/{CoreName}/admin/ping"), "docker compose up -d", response => response.IsSuccessStatusCode);
            IsSolrCloud = await IsRunningAsSolrCloudAsync();

            var serviceCollection = new ServiceCollection();
            serviceCollection.AddLogging();
            serviceCollection.AddSolrCore(options => options.BaseAddress = Address)
                .AddSolrRepository<string, Product>(CoreName)
                .AddSolrRepository<string, Product>(ArchiveKey, options => options.CoreName = ArchiveCoreName)
                .AddSolrRepository<string, Note>(CoreName)
                .AddSolrRepository<string, MissingCoreDocument>("core_that_does_not_exist")
                .AddSolrRepository<string, Ticket>(options =>
                {
                    options.CoreName = CoreName;
                    options.UseOverwriteProtection = true;
                })
                .UseWriteInterceptor<MarkDeletedInterceptor>();

            _services = serviceCollection.BuildServiceProvider();

            var jsonContextServices = new ServiceCollection();
            jsonContextServices.AddLogging();
            var solr = jsonContextServices.AddSolrCore(options => options.BaseAddress = Address)
                .AddSolrRepository<string, Product>(CoreName)
                .UseWriteInterceptor<MarkDeletedInterceptor>();
            ApplyJsonContext(solr, useJsonContext: true);
            _jsonContextServices = jsonContextServices.BuildServiceProvider();

            await Notes.DeleteAllAsync<Note>(SolrCommit.Hard);
            await ArchivedProducts.DeleteAllAsync<Note>(SolrCommit.Hard);
        }

        [OneTimeTearDown]
        public async Task StopAsync()
        {
            if (_services != null)
            {
                await _services.DisposeAsync();
            }

            if (_jsonContextServices != null)
            {
                await _jsonContextServices.DisposeAsync();
            }
        }

        // The fixtures that take a useJsonContext argument run a second time through IntegrationJsonContext, the way an app published with Native AOT reads and writes.
        public static ISolrRepository<string, Product> GetProducts(bool useJsonContext)
        {
            if (!useJsonContext)
            {
                return Products;
            }

            return (_jsonContextServices ?? throw new InvalidOperationException("Solr services are not started.")).GetRequiredService<ISolrRepository<string, Product>>();
        }

        public static SolrCoreBuilder ApplyJsonContext(SolrCoreBuilder solr, bool useJsonContext)
        {
#if NET9_0_OR_GREATER
            if (useJsonContext)
            {
                solr.UseJsonContext(IntegrationJsonContext.Default);
            }
#endif
            return solr;
        }

        private static async Task<bool> IsRunningAsSolrCloudAsync()
        {
            using var client = new HttpClient();
            var systemInfo = await client.GetStringAsync(new Uri(Address, "solr/admin/info/system?wt=json"));
            return systemInfo.Contains("\"mode\":\"solrcloud\"");
        }

        private static ISolrRepository<string, TEntity> GetRepository<TEntity>() where TEntity : class
        {
            return GetServices().GetRequiredService<ISolrRepository<string, TEntity>>();
        }

        private static ISolrRepository<string, TEntity> GetArchiveRepository<TEntity>() where TEntity : class
        {
            return GetServices().GetRequiredKeyedService<ISolrRepository<string, TEntity>>(ArchiveKey);
        }

        private static ServiceProvider GetServices()
        {
            return _services ?? throw new InvalidOperationException("Solr services are not started.");
        }

        public static async Task WaitForSolrAsync(Uri pingAddress, string startCommand, Func<HttpResponseMessage, bool> isReady)
        {
            var solrIsRequired = Environment.GetEnvironmentVariable("SOLRCORE_REQUIRE_SOLR") == "true";
            var timeout = solrIsRequired ? TimeSpan.FromSeconds(90) : TimeSpan.FromSeconds(30);
            using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

            var stopAt = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < stopAt)
            {
                if (await IsRespondingAsync(httpClient, pingAddress, isReady))
                {
                    return;
                }

                await Task.Delay(TimeSpan.FromSeconds(1));
            }

            var message = $"Solr is not responding at {pingAddress}. Start it with `{startCommand}`.";
            if (solrIsRequired)
            {
                Assert.Fail(message);
            }

            Assert.Ignore(message);
        }

        private static async Task<bool> IsRespondingAsync(HttpClient httpClient, Uri pingAddress, Func<HttpResponseMessage, bool> isReady)
        {
            try
            {
                using var response = await httpClient.GetAsync(pingAddress);
                return isReady(response);
            }
            catch (HttpRequestException)
            {
                return false;
            }
            catch (TaskCanceledException)
            {
                return false;
            }
        }
    }
}
