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

    public class SpellCheckWarningTests
    {
        private const string NoSpellCheck = "{\"response\":{\"numFound\":0,\"start\":0,\"docs\":[]}}";
        private const string EmptySpellCheck = "{\"response\":{\"numFound\":0,\"start\":0,\"docs\":[]},\"spellcheck\":{\"suggestions\":[],\"collations\":[]}}";
        private const string SectionNameInADocument = "{\"response\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"1\",\"name_s\":\"\\\"spellcheck\\\":\"}]}}";

        private RecordingHttpMessageHandler _handler = null!;
        private RecordingLoggerProvider _logs = null!;
        private ServiceProvider _provider = null!;

        [SetUp]
        public void Setup()
        {
            _handler = new RecordingHttpMessageHandler { ResponseContent = NoSpellCheck };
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
        public async Task GetAsync_WhenSolrLeavesOutTheSpellCheck_WarnsThatTheCoreIsNotSetUp()
        {
            await GetAsync("bkie");

            var warning = _logs.Messages.Single(message => message.Level == LogLevel.Warning);
            Assert.That(warning.Text, Does.Contain("/select handler of items").And.Contain("spellcheck component"));
        }

        [Test]
        public async Task GetAsync_WhenSolrReturnsTheSpellCheck_DoesNotWarn()
        {
            _handler.ResponseContent = EmptySpellCheck;

            await GetAsync("bkie");

            Assert.That(_logs.Messages.Where(message => message.Level >= LogLevel.Warning), Is.Empty);
        }

        [TestCase("!!!")]
        [TestCase("   ")]
        public async Task GetAsync_WithTextWithoutWords_DoesNotWarn(string text)
        {
            await GetAsync(text);

            Assert.That(_logs.Messages.Where(message => message.Level >= LogLevel.Warning), Is.Empty);
        }

        [Test]
        public async Task GetAsync_WhenOnlyADocumentHoldsTheSectionName_StillWarns()
        {
            _handler.ResponseContent = SectionNameInADocument;

            await GetAsync("bkie");

            Assert.That(_logs.Messages.Count(message => message.Level == LogLevel.Warning), Is.EqualTo(1));
        }

        private async Task GetAsync(string text)
        {
            var query = new QueryBuilder(new Q(new ByField("name_s", text)), new SpellCheck(text, new[] { "name_s" }));
            await _provider.GetRequiredService<ISolrRepository<string, PlainItem>>().GetAsync(query);
        }
    }
}
