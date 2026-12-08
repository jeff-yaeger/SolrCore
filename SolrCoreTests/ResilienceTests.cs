namespace SolrCoreTests
{
    using System.Net;
    using Fakes;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Http.Resilience;
    using Models;
    using SolrCore;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    // These check what the README says about adding Microsoft's standard resilience handler to SolrCore's HttpClient.
    public class ResilienceTests
    {
        private const string OneItem = "{\"response\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"1\"}]}}";

        private RecordingHttpMessageHandler _handler = null!;

        [SetUp]
        public void Setup()
        {
            _handler = new RecordingHttpMessageHandler { ResponseContent = OneItem };
        }

        [TearDown]
        public void TearDown()
        {
            _handler.Dispose();
        }

        [Test]
        public async Task AddStandardResilienceHandler_WhenSolrFailsOnce_RetriesTheSearch()
        {
            using var provider = CreateServices(retry => { });
            _handler.QueuedStatusCodes.Enqueue(HttpStatusCode.ServiceUnavailable);

            var response = await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(new QueryBuilder());

            Assert.Multiple(() =>
            {
                Assert.That(response.Response.Docs.Single().Id, Is.EqualTo("1"));
                Assert.That(_handler.Requests.Select(request => request.Method), Is.EqualTo(new[] { HttpMethod.Post, HttpMethod.Post }));
            });
        }

        [Test]
        public async Task AddStandardResilienceHandler_WhenSolrFailsOnceDuringAWrite_SendsTheWriteAgain()
        {
            using var provider = CreateServices(retry => { });
            _handler.QueuedStatusCodes.Enqueue(HttpStatusCode.ServiceUnavailable);

            await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().AddAsync(new PlainItem { Id = "1", Name = "name" });

            Assert.Multiple(() =>
            {
                Assert.That(_handler.Requests, Has.Count.EqualTo(2));
                Assert.That(_handler.Requests[1].Content, Is.EqualTo(_handler.Requests[0].Content));
            });
        }

        [Test]
        public async Task AddStandardResilienceHandler_WithRetriesOffForUnsafeMethods_StopsRetryingSearchesToo()
        {
            using var provider = CreateServices(retry => retry.DisableForUnsafeHttpMethods());
            _handler.QueuedStatusCodes.Enqueue(HttpStatusCode.ServiceUnavailable);

            var exception = await Assert.ThrowsAsync<SolrException>(() => provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(new QueryBuilder()));

            Assert.Multiple(() =>
            {
                Assert.That(exception?.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
                Assert.That(_handler.Requests, Has.Count.EqualTo(1));
            });
        }

        private ServiceProvider CreateServices(Action<HttpRetryStrategyOptions> configureRetry)
        {
            var services = new ServiceCollection();
            var solr = services.AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/"))
                .AddSolrRepository<string, PlainItem>("items");
            solr.HttpClient.ConfigurePrimaryHttpMessageHandler(() => _handler);
            solr.HttpClient.AddStandardResilienceHandler(options =>
            {
                options.Retry.Delay = TimeSpan.Zero;
                options.Retry.UseJitter = false;
                configureRetry(options.Retry);
            });
            return services.BuildServiceProvider();
        }
    }
}
