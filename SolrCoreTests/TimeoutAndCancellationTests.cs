namespace SolrCoreTests
{
    using System.Diagnostics;
    using Fakes;
    using Microsoft.Extensions.DependencyInjection;
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    public class TimeoutAndCancellationTests
    {
        private SilentSolrServer _silentSolr = null!;

        [SetUp]
        public void Setup()
        {
            _silentSolr = new SilentSolrServer();
        }

        [TearDown]
        public void TearDown()
        {
            _silentSolr.Dispose();
        }

        [Test]
        public async Task GetAsync_WhenSolrNeverAnswers_ThrowsATimeoutAfterTheConfiguredTimeout()
        {
            using var provider = CreateServices(TimeSpan.FromMilliseconds(300));
            var items = provider.GetRequiredService<ISolrRepository<string, PlainItem>>();
            var stopwatch = Stopwatch.StartNew();

            var exception = await Assert.CatchAsync<TaskCanceledException>(() => items.GetAsync(new QueryBuilder()));

            Assert.Multiple(() =>
            {
                Assert.That(exception?.InnerException, Is.InstanceOf<TimeoutException>());
                Assert.That(stopwatch.Elapsed, Is.GreaterThanOrEqualTo(TimeSpan.FromMilliseconds(250)).And.LessThan(TimeSpan.FromSeconds(5)));
            });
        }

        [Test]
        public async Task AddAsync_WhenSolrNeverAnswers_ThrowsATimeoutAfterTheConfiguredTimeout()
        {
            using var provider = CreateServices(TimeSpan.FromMilliseconds(300));
            var items = provider.GetRequiredService<ISolrRepository<string, PlainItem>>();

            var exception = await Assert.CatchAsync<TaskCanceledException>(() => items.AddAsync(new PlainItem { Id = "1" }));

            Assert.That(exception?.InnerException, Is.InstanceOf<TimeoutException>());
        }

        [Test]
        public async Task GetAsync_WhenCancelledWhileWaitingForSolr_StopsWaitingRightAway()
        {
            using var provider = CreateServices(TimeSpan.FromMinutes(5));
            var items = provider.GetRequiredService<ISolrRepository<string, PlainItem>>();
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
            var stopwatch = Stopwatch.StartNew();

            var exception = await Assert.CatchAsync<OperationCanceledException>(() => items.GetAsync(new QueryBuilder(), cancellationToken: cancellation.Token));

            Assert.Multiple(() =>
            {
                Assert.That(exception?.InnerException, Is.Not.InstanceOf<TimeoutException>());
                Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
                Assert.That(_silentSolr.ConnectionCount, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task SuggestAsync_WhenCancelledWhileWaitingForSolr_StopsWaitingRightAway()
        {
            using var provider = CreateServices(TimeSpan.FromMinutes(5));
            var items = provider.GetRequiredService<ISolrRepository<string, PlainItem>>();
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
            var stopwatch = Stopwatch.StartNew();

            await Assert.CatchAsync<OperationCanceledException>(() => items.SuggestAsync("bik", cancellationToken: cancellation.Token));

            Assert.Multiple(() =>
            {
                Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
                Assert.That(_silentSolr.ConnectionCount, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task BuildSuggesterAsync_WhenSolrNeverAnswers_ThrowsATimeoutAfterTheConfiguredTimeout()
        {
            using var provider = CreateServices(TimeSpan.FromMilliseconds(300));
            var items = provider.GetRequiredService<ISolrRepository<string, PlainItem>>();

            var exception = await Assert.CatchAsync<TaskCanceledException>(() => items.BuildSuggesterAsync());

            Assert.That(exception?.InnerException, Is.InstanceOf<TimeoutException>());
        }

        [Test]
        public async Task AutocompleteAsync_WhenTokenIsAlreadyCancelled_NeverConnectsToSolr()
        {
            using var provider = CreateServices(TimeSpan.FromMinutes(5));
            var items = provider.GetRequiredService<ISolrRepository<string, PlainItem>>();
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            await Assert.CatchAsync<OperationCanceledException>(() => items.Query().AutocompleteAsync(item => item.Name, "bik", cancellationToken: cancellation.Token));

            Assert.That(_silentSolr.ConnectionCount, Is.Zero);
        }

        [Test]
        public async Task AddAsync_WhenTokenIsAlreadyCancelled_NeverConnectsToSolr()
        {
            using var provider = CreateServices(TimeSpan.FromMinutes(5));
            var items = provider.GetRequiredService<ISolrRepository<string, PlainItem>>();
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            await Assert.CatchAsync<OperationCanceledException>(() => items.AddAsync(new PlainItem { Id = "1" }, cancellationToken: cancellation.Token));

            Assert.That(_silentSolr.ConnectionCount, Is.Zero);
        }

        [Test]
        public async Task GetAsync_WhenSolrDropsTheConnection_ThrowsHttpRequestExceptionAndTheNextRequestWorks()
        {
            using var droppingSolr = new DroppingSolrServer(connectionsToDrop: 1);
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = droppingSolr.Address)
                .AddSolrRepository<string, PlainItem>("items");
            using var provider = services.BuildServiceProvider();
            var items = provider.GetRequiredService<ISolrRepository<string, PlainItem>>();

            var dropped = await Assert.CatchAsync<HttpRequestException>(() => items.GetAsync(new QueryBuilder()));
            var afterwards = await items.GetAsync(new QueryBuilder());

            Assert.Multiple(() =>
            {
                Assert.That(dropped, Is.Not.Null);
                Assert.That(afterwards.Response.NumFound, Is.Zero);
            });
        }

        private ServiceProvider CreateServices(TimeSpan timeout)
        {
            var services = new ServiceCollection();
            services.AddSolrCore(options =>
                {
                    options.BaseAddress = _silentSolr.Address;
                    options.Timeout = timeout;
                })
                .AddSolrRepository<string, PlainItem>("items");
            return services.BuildServiceProvider();
        }
    }
}
