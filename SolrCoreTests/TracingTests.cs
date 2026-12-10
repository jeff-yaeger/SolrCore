namespace SolrCoreTests
{
    using System.Diagnostics;
    using System.Net;
    using Fakes;
    using Microsoft.Extensions.DependencyInjection;
    using Models;
    using SolrCore;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    public class TracingTests
    {
        private const string CoreName = "traced_items";
        private const string OneItem = "{\"response\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"1\"}]}}";

        private readonly List<Activity> _activities = new List<Activity>();
        private RecordingHttpMessageHandler _handler = null!;
        private ActivityListener _listener = null!;

        [SetUp]
        public void Setup()
        {
            _handler = new RecordingHttpMessageHandler { ResponseContent = OneItem };
            _activities.Clear();
            _listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == SolrCoreTracing.ActivitySourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> options) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity =>
                {
                    // Other tests may run Solr requests at the same time, so keep only this test's core.
                    if (Equals(activity.GetTagItem("db.collection.name"), CoreName))
                    {
                        lock (_activities)
                        {
                            _activities.Add(activity);
                        }
                    }
                }
            };
            ActivitySource.AddActivityListener(_listener);
        }

        [TearDown]
        public void TearDown()
        {
            _listener.Dispose();
            _handler.Dispose();
        }

        [Test]
        public async Task GetAsync_WhenTraced_RecordsAClientSpanWithTheDatabaseTags()
        {
            using var provider = CreateServices();

            await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(new QueryBuilder());

            var activity = _activities.Single();
            Assert.Multiple(() =>
            {
                Assert.That(activity.DisplayName, Is.EqualTo("select traced_items"));
                Assert.That(activity.Kind, Is.EqualTo(ActivityKind.Client));
                Assert.That(activity.Status, Is.EqualTo(ActivityStatusCode.Unset));
                Assert.That(activity.GetTagItem("db.system.name"), Is.EqualTo("solr"));
                Assert.That(activity.GetTagItem("db.operation.name"), Is.EqualTo("select"));
                Assert.That(activity.GetTagItem("db.response.status_code"), Is.EqualTo("200"));
                Assert.That(activity.GetTagItem("server.address"), Is.EqualTo("solr"));
                Assert.That(activity.GetTagItem("server.port"), Is.EqualTo(8983));
            });
        }

        [Test]
        public async Task SuggestAsync_WhenTraced_RecordsASuggestSpanWithoutTheText()
        {
            using var provider = CreateServices();
            _handler.ResponseContent = "{\"suggest\":{}}";

            await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().SuggestAsync("private text");

            var activity = _activities.Single();
            Assert.Multiple(() =>
            {
                Assert.That(activity.DisplayName, Is.EqualTo("suggest traced_items"));
                Assert.That(activity.GetTagItem("db.operation.name"), Is.EqualTo("suggest"));
                Assert.That(string.Join("|", activity.TagObjects.Select(tag => tag.Value)), Does.Not.Contain("private text"));
            });
        }

        [Test]
        public async Task AddAsync_WhenTraced_RecordsAnUpdateSpanWithoutTheDocument()
        {
            using var provider = CreateServices();

            await provider.GetRequiredService<ISolrRepository<string, PlainItem>>().AddAsync(new PlainItem { Id = "1", Name = "secret name" });

            var activity = _activities.Single();
            Assert.Multiple(() =>
            {
                Assert.That(activity.DisplayName, Is.EqualTo("update traced_items"));
                Assert.That(activity.GetTagItem("db.operation.name"), Is.EqualTo("update"));
                Assert.That(activity.TagObjects.Select(tag => tag.Value?.ToString()), Has.None.Contains("secret name"));
            });
        }

        [Test]
        public async Task GetAsync_WhenSolrFails_MarksTheSpanAsAnErrorWithoutSolrsMessage()
        {
            using var provider = CreateServices();
            _handler.StatusCode = HttpStatusCode.BadRequest;
            _handler.ResponseContent = "{\"error\":{\"msg\":\"Cannot parse 'secret query'\"}}";

            await Assert.ThrowsAsync<SolrException>(() => provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(new QueryBuilder()));

            var activity = _activities.Single();
            Assert.Multiple(() =>
            {
                Assert.That(activity.Status, Is.EqualTo(ActivityStatusCode.Error));
                Assert.That(activity.StatusDescription, Is.EqualTo("Solr returned 400"));
                Assert.That(activity.GetTagItem("error.type"), Is.EqualTo("400"));
                Assert.That(activity.GetTagItem("db.response.status_code"), Is.EqualTo("400"));
            });
        }

        [Test]
        public async Task GetAsync_WhenSolrCannotBeReached_MarksTheSpanWithTheExceptionType()
        {
            using var provider = CreateServices(new FailingHttpMessageHandler());

            await Assert.ThrowsAsync<HttpRequestException>(() => provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(new QueryBuilder()));

            var activity = _activities.Single();
            Assert.Multiple(() =>
            {
                Assert.That(activity.Status, Is.EqualTo(ActivityStatusCode.Error));
                Assert.That(activity.GetTagItem("error.type"), Is.EqualTo(typeof(HttpRequestException).FullName));
            });
        }

        private ServiceProvider CreateServices(HttpMessageHandler? handler = null)
        {
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/"))
                .AddSolrRepository<string, PlainItem>(CoreName)
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => handler ?? _handler);
            return services.BuildServiceProvider();
        }

        private sealed class FailingHttpMessageHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                throw new HttpRequestException("Connection refused");
            }
        }
    }
}
