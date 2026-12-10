namespace SolrCoreTests
{
    using Fakes;
    using Microsoft.Extensions.DependencyInjection;
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class CollapseTests
    {
        private const string CollapsedResponse =
            "{\"response\":{\"numFound\":3,\"start\":0,\"docs\":[{\"id\":\"1\",\"name_s\":\"Bike\"},{\"id\":\"4\"},{\"id\":\"6\",\"name_s\":\"Bell\"}]},"
            + "\"expanded\":{\"Bike\":{\"numFound\":2,\"start\":0,\"docs\":[{\"id\":\"2\",\"name_s\":\"Bike\"}]},\"\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"5\"}]}}}";

        private readonly bool _useJsonContext;
        private RecordingHttpMessageHandler _handler = null!;
        private ServiceProvider _provider = null!;
        private ISolrRepository<string, CatalogItem> _items = null!;
        private Dictionary<string, string> _translations = null!;

        public CollapseTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        [SetUp]
        public void Setup()
        {
            _handler = new RecordingHttpMessageHandler { ResponseContent = CollapsedResponse };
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
            _translations = new Dictionary<string, string> { { "Name", "name_s" }, { "Price", "price_d" } };
        }

        [TearDown]
        public void TearDown()
        {
            _provider.Dispose();
            _handler.Dispose();
        }

        [Test]
        public void Render_WithACollapse_KeepsTheMostRelevantAndEachDocumentWithoutAValue()
        {
            var queryBuilder = new QueryBuilder(new Collapse("Name"));

            Assert.That(queryBuilder.Render(new Builder(_translations)), Is.EqualTo("?q=*:*&indent=false&fq={!collapse field=name_s sort='score desc,id asc' nullPolicy=expand}"));
        }

        [Test]
        public void Render_WithASortAndCollapsedDocuments_KeepsTheFirstInThatOrderAndAsksForTheRestInIt()
        {
            var queryBuilder = new QueryBuilder(new Collapse("Name", [new Sort("Price", SortDirection.Desc)], CollapseMissing.KeepOne, includeCollapsed: 3));

            const string Order = "exists(price_d) desc,price_d desc,id asc";
            Assert.That(queryBuilder.Render(new Builder(_translations)), Is.EqualTo(
                $"?q=*:*&indent=false&fq={{!collapse field=name_s sort='{Order}' nullPolicy=collapse}}&expand=true&expand.rows=3&expand.sort={Order}&expand.nullGroup=true"));
        }

        [TestCase(CollapseMissing.KeepEach, "expand")]
        [TestCase(CollapseMissing.KeepOne, "collapse")]
        [TestCase(CollapseMissing.LeaveOut, "ignore")]
        public void Render_WithEachWayToHandleMissingValues_SendsSolrsNullPolicy(CollapseMissing missing, string nullPolicy)
        {
            var queryBuilder = new QueryBuilder(new Collapse("Name", missing: missing));

            Assert.That(queryBuilder.Render(new Builder(_translations)), Does.EndWith($" nullPolicy={nullPolicy}}}"));
        }

        [Test]
        public void Render_WithASortOnTheId_DoesNotAddTheIdAgain()
        {
            var queryBuilder = new QueryBuilder(new Collapse("Name", [new Sort("id", SortDirection.Desc)]));

            Assert.That(queryBuilder.Render(new Builder(_translations)), Does.Contain("sort='id desc' "));
        }

        [Test]
        public void Render_WithoutCollapsedDocumentsAndKeepOne_DoesNotAskForTheGroupWithoutAValue()
        {
            var queryBuilder = new QueryBuilder(new Collapse("Name", missing: CollapseMissing.KeepOne));

            Assert.That(queryBuilder.Render(new Builder(_translations)), Does.Not.Contain("expand"));
        }

        [Test]
        public void Collapse_WithAPieceThatIsntASort_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new Collapse("Name", [new Rows(5)]));
        }

        [Test]
        public void Collapse_WithNegativeCollapsedDocuments_ThrowsArgumentOutOfRangeException()
        {
            Assert.Multiple(() =>
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => new Collapse("Name", includeCollapsed: -1));
                Assert.Throws<ArgumentOutOfRangeException>(() => _items.Query().CollapseBy(item => item.Name, includeCollapsed: -1));
            });
        }

        [Test]
        public void CollapseBy_WithASortWrittenAfterIt_KeepsTheFirstInTheQuerysOrder()
        {
            var query = _items.Where(item => item.Active).CollapseBy(item => item.Name).OrderByDescending(item => item.Price);

            Assert.That(Render(query), Is.EqualTo(
                "?fq=active_b:true&q=*:*&indent=false&sort=exists(price_d) desc,price_d desc&fq={!collapse field=name_s sort='exists(price_d) desc,price_d desc,id asc' nullPolicy=expand}"));
        }

        [Test]
        public void CollapseBy_CalledTwice_KeepsTheLastOne()
        {
            var query = _items.Query().CollapseBy(item => item.Name).CollapseBy(item => item.Quantity, CollapseMissing.LeaveOut);

            Assert.That(Render(query), Is.EqualTo("?q=*:*&indent=false&fq={!collapse field=quantity_i sort='score desc,id asc' nullPolicy=ignore}"));
        }

        [Test]
        public async Task ToResponseAsync_WithCollapsedDocuments_ReadsThemByTheKeptDocumentsValue()
        {
            var response = await _items.Query().CollapseBy(item => item.Name, CollapseMissing.KeepOne, includeCollapsed: 1).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(ReadParameters(_handler.Requests.Single()), Does.Contain("&expand=true&expand.rows=1&expand.sort=score desc,id asc&expand.nullGroup=true"));
                Assert.That(response.Response.Docs.Select(item => item.Id), Is.EqualTo(new[] { "1", "4", "6" }));
                Assert.That(response.GetCollapsed("Bike").NumFound, Is.EqualTo(2));
                Assert.That(response.GetCollapsed("Bike").Docs.Single().Id, Is.EqualTo("2"));
                Assert.That(response.GetCollapsed(null).Docs.Single().Id, Is.EqualTo("5"));
                Assert.That(response.GetCollapsed("Bell").NumFound, Is.Zero);
                Assert.That(response.GetCollapsed("Bell").Docs, Is.Empty);
            });
        }

        [Test]
        public async Task CountAsync_WithCollapseBy_CountsTheKeptDocuments()
        {
            var count = await _items.Query().CollapseBy(item => item.Name).CountAsync();

            Assert.Multiple(() =>
            {
                Assert.That(count, Is.EqualTo(3));
                Assert.That(ReadParameters(_handler.Requests.Single()), Does.Contain("&rows=0&").And.Contain("fq={!collapse field=name_s "));
            });
        }

        [Test]
        public async Task AsAsyncEnumerable_WithCollapsedDocuments_CollapsesWithoutAskingForThem()
        {
            _handler.ResponseContent = "{\"response\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"1\"}]},\"nextCursorMark\":\"A1\"}";

            await foreach (var _ in _items.Query().CollapseBy(item => item.Name, includeCollapsed: 2).AsAsyncEnumerable())
            {
            }

            var parameters = ReadParameters(_handler.Requests.Single());
            Assert.Multiple(() =>
            {
                Assert.That(parameters, Does.Contain("fq={!collapse field=name_s sort='score desc,id asc' nullPolicy=expand}"));
                Assert.That(parameters, Does.Not.Contain("expand="));
            });
        }

        [Test]
        public async Task DeleteAsync_WithCollapseBy_ThrowsInvalidOperationException()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => _items.Where(item => item.Active).CollapseBy(item => item.Name).DeleteAsync());
        }

        [Test]
        public void GroupBy_AfterCollapseBy_ThrowsInvalidOperationException()
        {
            var query = _items.Query().CollapseBy(item => item.Name);

            var exception = Assert.Throws<InvalidOperationException>(() => query.GroupBy(item => item.Quantity));

            Assert.That(exception!.Message, Does.Contain("Solr rejects a search that both collapses and groups"));
        }

        [Test]
        public void Render_WithATypedSort_KeepsTheFirstInThatOrder()
        {
            var queryBuilder = new QueryBuilder(new Collapse("Name", [new Sort<CatalogItem>(nameof(CatalogItem.Price), SortDirection.Desc)]));

            Assert.That(queryBuilder.Render(new Builder(_translations)), Does.Contain("sort='exists(price_d) desc,price_d desc,id asc' "));
        }

        [Test]
        public void Render_WithSeveralSorts_KeepsTheFirstInTheirCombinedOrder()
        {
            var query = _items.Query().CollapseBy(item => item.Name).OrderBy(item => item.Quantity).ThenByDescending(item => item.Price);

            Assert.That(Render(query), Does.Contain("sort='exists(quantity_i) asc,quantity_i asc,exists(price_d) desc,price_d desc,id asc' "));
        }

        [Test]
        public async Task ToResponseAsync_WithAnExpandedSectionAndNoCollapsedDocuments_ReadsAnEmptyDictionary()
        {
            _handler.ResponseContent = "{\"response\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"1\"}]},\"expanded\":{}}";

            var response = await _items.Query().CollapseBy(item => item.Name, includeCollapsed: 2).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.Collapsed, Is.Empty);
                Assert.That(response.GetCollapsed("1").Docs, Is.Empty);
            });
        }

        private static string ReadParameters(RecordedRequest request)
        {
            return Uri.UnescapeDataString(request.Content.Replace('+', ' '));
        }

        private static string Render(SolrQuery<string, CatalogItem> query)
        {
            return query.ToQueryBuilder().Render(new Builder());
        }
    }
}
