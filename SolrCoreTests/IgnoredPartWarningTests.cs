namespace SolrCoreTests
{
    using Fakes;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;
    using Models;
    using SolrCore;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    public class IgnoredPartWarningTests
    {
        private const string NoItems = "{\"response\":{\"numFound\":0,\"start\":0,\"docs\":[]}}";

        private RecordingHttpMessageHandler _handler = null!;
        private RecordingLoggerProvider _logs = null!;
        private ServiceProvider _provider = null!;

        [SetUp]
        public void Setup()
        {
            _handler = new RecordingHttpMessageHandler { ResponseContent = NoItems };
            _logs = new RecordingLoggerProvider();
            var services = new ServiceCollection();
            services.AddLogging(logging => logging.AddProvider(_logs));
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/"))
                .AddSolrRepository<string, PlainItem>("items")
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => _handler);
            _provider = services.BuildServiceProvider();
        }

        [TearDown]
        public void TearDown()
        {
            _provider.Dispose();
            _handler.Dispose();
            _logs.Dispose();
        }

        [Test]
        public async Task GetAsync_WithAQueryOutsideQOrFQ_WarnsWithOnlyTheFieldName()
        {
            var query = new QueryBuilder(new Q(new ByField("name_s", "Bike")), new SameOperatorQuery(new ByField("id", "secret 1"), new ByField("id", "secret 2")));

            await _provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(query);

            var warning = _logs.Messages.Single(message => message.Level == LogLevel.Warning);
            Assert.Multiple(() =>
            {
                Assert.That(warning.Text, Does.Contain("starts with \"id\"").And.Contain("inside Q or FQ"));
                Assert.That(warning.Text, Does.Not.Contain("secret"));
            });
        }

        [Test]
        public async Task GetAsync_WithOnlySolrParameters_DoesNotWarn()
        {
            var query = new QueryBuilder(
                new Q(new ByField("name_s", "a=b c:d")),
                new FQ(new ByField("id", "1")),
                new FL(new Fields("id")),
                new Sort("name_s"),
                new Start(1),
                new Rows(5),
                new Group("name_s"),
                new QOperator(QueryOperator.And));

            await _provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(query);

            Assert.That(_logs.Messages.Where(message => message.Level >= LogLevel.Warning), Is.Empty);
        }

        private sealed record LogMessage(LogLevel Level, string Text);

        private sealed class RecordingLoggerProvider : ILoggerProvider
        {
            public List<LogMessage> Messages { get; } = new List<LogMessage>();

            public ILogger CreateLogger(string categoryName)
            {
                return new RecordingLogger(Messages);
            }

            public void Dispose()
            {
            }
        }

        private sealed class RecordingLogger : ILogger
        {
            private readonly List<LogMessage> _messages;

            public RecordingLogger(List<LogMessage> messages)
            {
                _messages = messages;
            }

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull
            {
                return null;
            }

            public bool IsEnabled(LogLevel logLevel)
            {
                return true;
            }

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (_messages)
                {
                    _messages.Add(new LogMessage(logLevel, formatter(state, exception)));
                }
            }
        }
    }
}
