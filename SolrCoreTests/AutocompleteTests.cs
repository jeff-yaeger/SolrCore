namespace SolrCoreTests
{
    using System.Text.Json;
    using Fakes;
    using Microsoft.Extensions.DependencyInjection;
    using Models;
    using SolrCore;
    using SolrCore.Autocompletion;
    using SolrCore.Linq;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;
    using SolrCore.Serializer;

    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class AutocompleteTests
    {
        private const string CompletionResponse =
            "{\"response\":{\"numFound\":6,\"start\":0,\"docs\":[]},\"facet_counts\":{\"facet_queries\":{},\"facet_fields\":{"
            + "\"solrcore_completions_start\":[\"Bike Helmet\",3,\"Bike Lock\",1],"
            + "\"solrcore_completions_words\":[\"Mountain Bike\",4,\"Bike Helmet\",3,\"Red Bike\",2]}}}";

        private readonly bool _useJsonContext;
        private RecordingHttpMessageHandler _handler = null!;
        private ServiceProvider _provider = null!;
        private ISolrRepository<string, CatalogItem> _items = null!;

        public AutocompleteTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        [SetUp]
        public void Setup()
        {
            _handler = new RecordingHttpMessageHandler { ResponseContent = CompletionResponse };
            var services = new ServiceCollection();
            var solr = services.AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/")).AddSolrRepository<string, CatalogItem>("items");
            solr.HttpClient.ConfigurePrimaryHttpMessageHandler(() => _handler);
#if NET9_0_OR_GREATER
            if (_useJsonContext)
            {
                solr.UseJsonContext(TestJsonContext.Default);
            }
#endif
            _provider = services.BuildServiceProvider();
            _items = _provider.GetRequiredService<ISolrRepository<string, CatalogItem>>();
        }

        [TearDown]
        public void TearDown()
        {
            _provider.Dispose();
            _handler.Dispose();
        }

        [Test]
        public void Render_WithAnAutocomplete_AsksForValuesThatStartWithTheTextAndValuesWithAWordThatDoes()
        {
            var queryBuilder = new QueryBuilder(new Autocomplete("Name", "bik", count: 5));

            Assert.That(queryBuilder.Render(new Builder(new Dictionary<string, string> { { "Name", "name_s" } })), Is.EqualTo(
                "?q=*:*&indent=false&facet=true&f.name_s.facet.limit=5&f.name_s.facet.mincount=1&f.name_s.facet.sort=count"
                + "&facet.field={!key=solrcore_completions_start facet.matches=$solrcore.completions.start}name_s"
                + @"&solrcore.completions.start=(?isu)\Qbik\E.*"
                + "&facet.field={!key=solrcore_completions_words facet.matches=$solrcore.completions.words}name_s"
                + @"&solrcore.completions.words=(?isu).*[^\p{L}\p{N}]\Qbik\E.*"));
        }

        [Test]
        public void Render_WithoutAnyWord_AsksOnlyForValuesThatStartWithTheText()
        {
            var queryBuilder = new QueryBuilder(new Autocomplete("name_s", "bik", anyWord: false));

            var rendered = queryBuilder.Render(new Builder());
            Assert.Multiple(() =>
            {
                Assert.That(rendered, Does.Contain("&f.name_s.facet.limit=10&").And.Contain("{!key=solrcore_completions_start "));
                Assert.That(rendered, Does.Not.Contain("solrcore_completions_words"));
            });
        }

        [TestCase("bike.*", @"\Qbike.*\E")]
        [TestCase("(red} & $x", @"\Q(red} & $x\E")]
        [TestCase(@"a\Eb", @"\Qa\E\\E\Qb\E")]
        [TestCase(@"back\", @"\Qback\\E")]
        [TestCase("  bik", @"\Qbik\E")]
        public void Render_WithRegularExpressionSyntaxInTheText_MatchesItAsPlainText(string text, string expected)
        {
            var queryBuilder = new QueryBuilder(new Autocomplete("name_s", text, anyWord: false));

            Assert.That(queryBuilder.Render(new Builder()), Does.EndWith($"&solrcore.completions.start=(?isu){expected}.*"));
        }

        [TestCase("")]
        [TestCase("   ")]
        public void Render_WithEmptyText_AsksForNothing(string text)
        {
            var queryBuilder = new QueryBuilder(new Autocomplete("name_s", text));

            Assert.That(queryBuilder.Render(new Builder()), Is.EqualTo("?q=*:*&indent=false"));
        }

        [Test]
        public void Autocomplete_WithACountThatIsntPositive_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Autocomplete("name_s", "bik", count: 0));
        }

        [Test]
        public async Task AutocompleteAsync_WithACountThatIsntPositive_ThrowsArgumentOutOfRangeException()
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _items.Query().AutocompleteAsync(item => item.Name, "bik", count: -1));
        }

        [Test]
        public async Task AutocompleteAsync_WhenCalled_ReturnsStartMatchesFirstThenWordMatchesWithoutRepeats()
        {
            var completions = await _items.Query().AutocompleteAsync(item => item.Name, "bik");

            Assert.That(completions, Is.EqualTo(new[]
            {
                new Completion("Bike Helmet", 3),
                new Completion("Bike Lock", 1),
                new Completion("Mountain Bike", 4),
                new Completion("Red Bike", 2)
            }));
        }

        [Test]
        public async Task AutocompleteAsync_WithASmallerCount_ReturnsThatMany()
        {
            var completions = await _items.Query().AutocompleteAsync(item => item.Name, "bik", count: 3);

            Assert.Multiple(() =>
            {
                Assert.That(completions.Select(completion => completion.Text), Is.EqualTo(new[] { "Bike Helmet", "Bike Lock", "Mountain Bike" }));
                Assert.That(ReadParameters(_handler.Requests.Single()), Does.Contain("&f.name_s.facet.limit=3&"));
            });
        }

        [Test]
        public async Task AutocompleteAsync_WithFiltersSearchesAndASort_SendsTheFiltersAndSearchesWithNoRows()
        {
            await _items.Where(item => item.Active).Search(item => item.Description == "red").OrderBy(item => item.Price).Skip(5).Take(2)
                .AutocompleteAsync(item => item.Tags, "bik");

            var parameters = ReadParameters(_handler.Requests.Single());
            Assert.Multiple(() =>
            {
                Assert.That(_handler.Requests.Single().Uri.AbsolutePath, Is.EqualTo("/solr/items/select"));
                Assert.That(parameters, Does.Contain("fq=active_b:true").And.Contain("q=Description:red").And.Contain("rows=0"));
                Assert.That(parameters, Does.Contain("}tags_ss&"));
                Assert.That(parameters, Does.Not.Contain("&sort=").And.Not.Contain("&start="));
            });
        }

        [Test]
        public async Task AutocompleteAsync_WithCollapseBy_CompletesFromTheKeptDocuments()
        {
            await _items.Query().CollapseBy(item => item.Quantity, includeCollapsed: 2).AutocompleteAsync(item => item.Name, "bik");

            var parameters = ReadParameters(_handler.Requests.Single());
            Assert.Multiple(() =>
            {
                Assert.That(parameters, Does.Contain("fq={!collapse field=quantity_i sort='score desc,id asc' nullPolicy=expand}"));
                Assert.That(parameters, Does.Not.Contain("expand="));
            });
        }

        [TestCase("")]
        [TestCase(" ")]
        public async Task AutocompleteAsync_WithEmptyText_ReturnsNothingWithoutAskingSolr(string text)
        {
            var completions = await _items.Query().AutocompleteAsync(item => item.Name, text);

            Assert.Multiple(() =>
            {
                Assert.That(completions, Is.Empty);
                Assert.That(_handler.Requests, Is.Empty);
            });
        }

        [Test]
        public async Task ToResponseAsync_WithAnAutocompleteOfYourOwn_ReadsTheCompletions()
        {
            var response = await _items.GetAsync(new QueryBuilder(new Autocomplete("Name", "bik")));

            Assert.That(response.Completions.Select(completion => completion.Text), Is.EqualTo(new[] { "Bike Helmet", "Bike Lock", "Mountain Bike", "Red Bike" }));
        }

        [Test]
        public async Task ToResponseAsync_WithoutAnAutocomplete_HasNoCompletions()
        {
            _handler.ResponseContent = "{\"response\":{\"numFound\":0,\"start\":0,\"docs\":[]},\"facet_counts\":{\"facet_fields\":{\"name_s\":[\"Bike\",2]}}}";

            var response = await _items.Query().ToResponseAsync();

            Assert.That(response.Completions, Is.Empty);
        }

        [Test]
        public void CompletionResultsConverter_WithFacetsWrittenAsObjects_ReadsThemTheSameWay()
        {
            const string Json = "{\"facet_fields\":{\"solrcore_completions_start\":{\"Bike\":2},\"solrcore_completions_words\":{\"Red Bike\":1,\"Bike\":2}}}";

            var completions = JsonSerializer.Deserialize<CompletionResults>(Json)!;

            Assert.That(completions, Is.EqualTo(new[] { new Completion("Bike", 2), new Completion("Red Bike", 1) }));
        }

        [Test]
        public void CompletionResultsConverter_WhenWrittenAndReadBack_KeepsTheOrder()
        {
            var completions = JsonSerializer.Deserialize<CompletionResults>("{\"facet_fields\":{\"solrcore_completions_words\":[\"Red Bike\",1,\"Blue Bike\",4]}}")!;

            var readBack = JsonSerializer.Deserialize<CompletionResults>(JsonSerializer.Serialize(completions))!;

            Assert.That(readBack, Is.EqualTo(new[] { new Completion("Red Bike", 1), new Completion("Blue Bike", 4) }));
        }

        private static string ReadParameters(RecordedRequest request)
        {
            return Uri.UnescapeDataString(request.Content.Replace('+', ' '));
        }
    }
}
