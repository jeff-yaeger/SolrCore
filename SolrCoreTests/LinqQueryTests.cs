namespace SolrCoreTests
{
    using System.Globalization;
    using System.Linq.Expressions;
    using Fakes;
    using Microsoft.Extensions.DependencyInjection;
    using Models;
    using SolrCore;
    using SolrCore.Facets;
    using SolrCore.Highlighting;
    using SolrCore.Linq;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;
    using SolrCore.SpellChecking;

    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class LinqQueryTests
    {
        private const string ExpectedFacets =
            "json.facet={\"Name\":{\"type\":\"terms\",\"field\":\"name_s\",\"limit\":5,\"refine\":true},\"Price\":{\"type\":\"range\",\"field\":\"price_d\",\"start\":0,\"end\":100,\"gap\":25},\"cheap\":{\"type\":\"query\",\"q\":\"price_d:[* TO \\\"10\\\"}\"}}";

        private const string ExpectedDateFacet =
            "json.facet={\"Created\":{\"type\":\"range\",\"field\":\"created_dt\",\"start\":\"2026-01-01T00:00:00Z\",\"end\":\"2027-01-01T00:00:00Z\",\"gap\":\"+1MONTH\"}}";

        private const string ExpectedStats =
            @"json.facet={""MinimumPrice"":{""type"":""query"",""q"":""*:*"",""domain"":{""excludeTags"":""price""},""facet"":{""MinimumPrice"":""min(price_d)""}},""Name"":{""type"":""terms"",""field"":""name_s"",""limit"":10,""refine"":true,""facet"":{""AveragePrice"":""avg(price_d)"",""AveragePrice.valueCount"":""countvals(price_d)"",""tagCount"":""unique(tags_ss)""}}}";

        private const string ExpectedSubFacets =
            @"json.facet={""Name"":{""type"":""terms"",""field"":""name_s"",""limit"":10,""refine"":true,""facet"":{""Price"":{""type"":""range"",""field"":""price_d"",""start"":0,""end"":100,""gap"":50},""cheap"":{""type"":""query"",""q"":""price_d:[* TO \""10\""}""}}}}";

        private const string SubFacetResponse =
            @"{""response"":{""numFound"":3,""start"":0,""docs"":[]},""facets"":{""count"":3,""Name"":{""buckets"":[{""val"":""Bike"",""count"":2,""Price"":{""buckets"":[{""val"":0.0,""count"":1},{""val"":50.0,""count"":1}]},""cheap"":{""count"":1}},{""val"":""Bell"",""count"":1}]}}}";

        private const string FacetResponse =
            "{\"response\":{\"numFound\":2,\"start\":0,\"docs\":[]},\"facets\":{\"count\":2,\"Name\":{\"buckets\":[{\"val\":\"Bike\",\"count\":1},{\"val\":\"Bell\",\"count\":1}]},\"Price\":{\"buckets\":[{\"val\":0.0,\"count\":2}]},\"cheap\":{\"count\":1}}}";

        private const string ExpectedExcludedFacet =
            "json.facet={\"Name\":{\"type\":\"terms\",\"field\":\"name_s\",\"limit\":10,\"refine\":true,\"domain\":{\"excludeTags\":\"name\"}}}";

        private const string SpellCheckResponse =
            @"{""response"":{""numFound"":0,""start"":0,""docs"":[]},""spellcheck"":{""suggestions"":[""bkie"",{""numFound"":2,""startOffset"":0,""endOffset"":4,""suggestion"":[""bike"",""blue""]},""helmt"",{""numFound"":1,""startOffset"":7,""endOffset"":12,""suggestion"":[""helmet""]}],"
            + @"""collations"":[""collation"",{""collationQuery"":""bike \\& helmet"",""hits"":3,""misspellingsAndCorrections"":[""bkie"",""bike"",""helmt"",""helmet""]},""collation"",{""collationQuery"":""blue \\& helmet"",""hits"":1,""misspellingsAndCorrections"":[""bkie"",""blue"",""helmt"",""helmet""]}]}}";

        private const string ExpectedHighlight =
            "hl=true&hl.method=unified&hl.requireFieldMatch=true&hl.fragsizeIsMinimum=false&hl.encoder=html&hl.fl=Description,name_s&f.Description.hl.snippets=2&f.Description.hl.fragsize=100&f.name_s.hl.snippets=1&f.name_s.hl.fragsize=200";

        private const string HighlightResponse =
            "{\"response\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"1\",\"name_s\":\"Red Bike\"}]},\"highlighting\":{\"1\":{\"name_s\":[\"<em>Red</em> Bike\"],\"Description\":[]}}}";

        private const string GroupResponse =
            "{\"grouped\":{\"name_s\":{\"matches\":4,\"ngroups\":3,\"groups\":[{\"groupValue\":\"Bike\",\"doclist\":{\"numFound\":2,\"start\":0,\"docs\":[{\"id\":\"1\"}]}},{\"groupValue\":5.0,\"doclist\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"2\"}]}},{\"groupValue\":null,\"doclist\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"3\"}]}}]}}}";

        private const string ExpectedAnyFilter =
            @"?fq=(active_b:true AND {!parent which=""*:* -_nest_path_:*"" score=max v='(+_nest_path_:\\/parts +price_d:{""100"" TO *])'})&q=*:*&indent=false";

        private const string ExpectedQuotedAnyFilter =
            @"?fq={!parent which=""*:* -_nest_path_:*"" score=max v='(+_nest_path_:\\/parts +name_s:O\'Brien)'}&q=*:*&indent=false";

        private const string ExpectedAllFilter =
            @"?fq=(*:* -({!parent which=""*:* -_nest_path_:*"" score=max v='(+_nest_path_:\\/parts +(*:* -(price_d:[* TO ""10""})))'}))&q=*:*&indent=false";

        private const string ExpectedPlainAnyFilter =
            @"?fq={!parent which=""*:* -_nest_path_:*"" score=max v='(+_nest_path_:\\/parts)'}&q=*:*&indent=false";

        private const string ExpectedNoChildrenFilter =
            @"?fq=(*:* -({!parent which=""*:* -_nest_path_:*"" score=max v='(+_nest_path_:\\/parts)'}))&q=*:*&indent=false";

        private const string ScoredResponse =
            "{\"response\":{\"numFound\":2,\"start\":0,\"docs\":[{\"id\":\"1\",\"name_s\":\"Bike\",\"score\":2.5},{\"id\":\"2\",\"name_s\":\"Bell\",\"score\":0.75}]}}";

        private const string TwoItems = "{\"response\":{\"numFound\":2,\"start\":0,\"docs\":[{\"id\":\"1\",\"name_s\":\"Bike\"},{\"id\":\"2\",\"name_s\":\"Bell\"}]}}";

        private readonly bool _useJsonContext;
        private RecordingHttpMessageHandler _handler = null!;
        private ServiceProvider _provider = null!;
        private ISolrRepository<string, CatalogItem> _items = null!;

        public LinqQueryTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        [SetUp]
        public void Setup()
        {
            _handler = new RecordingHttpMessageHandler { ResponseContent = TwoItems };
            var services = new ServiceCollection();
            var solr = services.AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/"))
                .AddSolrRepository<string, CatalogItem>("items")
                .AddSolrRepository<string, StandardSoftDeleteItem>("soft_items");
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

        [TestCaseSource(nameof(Predicates))]
        public void Where_WithAPredicate_SendsItAsAFilter(System.Linq.Expressions.Expression<Func<CatalogItem, bool>> predicate, string expectedFilter)
        {
            Assert.That(Render(_items.Where(predicate)), Is.EqualTo($"?fq={expectedFilter}&q=*:*&indent=false"));
        }

        private static IEnumerable<TestCaseData> Predicates()
        {
            yield return Case(item => item.Name == "Bike", "name_s:Bike", "equals");
            yield return Case(item => item.Name != "Bike", "(*:* -(name_s:Bike))", "not equals");
            yield return Case(item => item.Price > 10.5, "price_d:{\"10.5\" TO *]", "greater than");
            yield return Case(item => item.Price >= 10.5, "price_d:[\"10.5\" TO *]", "at least");
            yield return Case(item => item.Price < 10.5, "price_d:[* TO \"10.5\"}", "less than");
            yield return Case(item => item.Price <= 10.5, "price_d:[* TO \"10.5\"]", "at most");
            yield return Case(item => 10.5 < item.Price, "price_d:{\"10.5\" TO *]", "value on the left");
            yield return Case(item => item.Name == "Bike" && (item.Price > 5 || item.Active), "(name_s:Bike AND (price_d:{\"5\" TO *] OR active_b:true))", "and with or");
            yield return Case(item => !(item.Name == "Bike" || item.Name == "Bell"), "(*:* -((name_s:Bike OR name_s:Bell)))", "not");
            yield return Case(item => item.Name == null, "(*:* -(name_s:*))", "equals null");
            yield return Case(item => item.Name != null, "name_s:*", "not null");
            yield return Case(item => item.Active, "active_b:true", "boolean property");
            yield return Case(item => !item.Active, "(*:* -(active_b:true))", "negated boolean property");
            yield return Case(item => item.Active == false, "active_b:false", "boolean compared with false");
            yield return Case(item => item.Quantity.HasValue, "quantity_i:*", "HasValue");
            yield return Case(item => item.Quantity!.Value > 2, "quantity_i:{\"2\" TO *]", "nullable Value");
            yield return Case(item => item.Quantity > 2, "quantity_i:{\"2\" TO *]", "nullable compared directly");
            yield return Case(item => item.Status == CatalogStatus.Sold, "status_i:2", "enum as its number");
            yield return Case(item => item.Status > CatalogStatus.Draft, "status_i:{\"1\" TO *]", "enum saved as a number compared by size");
            yield return Case(item => item.StatusName == CatalogStatus.Sold, "statusName_s:Sold", "enum with JsonStringEnumConverter on the property");
            yield return Case(item => item.StatusName != CatalogStatus.Sold, "(*:* -(statusName_s:Sold))", "enum by name not equal");
            yield return Case(item => item.StatusName == null, "(*:* -(statusName_s:*))", "enum by name equals null");
            yield return Case(item => item.Size == CatalogSize.ExtraLarge, "size_s:extra\\-large", "enum with a naming policy on the enum type");
            yield return Case(item => item.Size == (CatalogSize)99, "size_s:99", "enum value the type doesn't define");
            yield return Case(item => new[] { CatalogSize.Small, CatalogSize.ExtraLarge }.Contains(item.Size), "(size_s:small OR size_s:extra\\-large)", "Contains with enums saved by name");
            yield return Case(item => new List<CatalogStatus?> { CatalogStatus.Draft, null }.Contains(item.StatusName), "(statusName_s:Draft OR (*:* -(statusName_s:*)))", "Contains with a nullable enum saved by name");
            yield return Case(item => item.Sizes!.Contains(CatalogSize.ExtraLarge), "sizes_ss:extra\\-large", "list of enums saved by name");
            yield return Case(item => item.Created >= new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), "created_dt:[\"2026-01-02T03:04:05Z\" TO *]", "date");
            yield return Case(item => item.Name!.StartsWith("Red B"), "name_s:Red\\ B*", "StartsWith");
            yield return Case(item => item.Tags!.Contains("red"), "tags_ss:red", "field with more than one value");
            yield return Case(item => item.Description == "Shiny", "Description:Shiny", "property without SolrFieldName");
            yield return Case(item => item.Name == "a:b (c)", "name_s:a\\:b\\ \\(c\\)", "special characters");
        }

        [Test]
        public void Where_WithCapturedVariablesAndMethodCalls_SendsTheirValues()
        {
            var name = "Bike";
            var limits = new { Price = 20.0 };

            var query = _items.Where(item => item.Name == name && item.Price < limits.Price && item.Quantity == GetQuantity());

            Assert.That(Render(query), Is.EqualTo("?fq=((name_s:Bike AND price_d:[* TO \"20\"}) AND quantity_i:3)&q=*:*&indent=false"));
        }

        [TestCase(null, "?q=*:*&indent=false")]
        [TestCase(" Bike ", "?fq=name_s:Bike&q=*:*&indent=false")]
        public void Where_WithAnOptionalFilter_OnlySendsItWhenTheValueIsSet(string? name, string expected)
        {
            var query = _items.Where(item => name == null || item.Name == name.Trim());

            Assert.That(Render(query), Is.EqualTo(expected));
        }

        [Test]
        public void Where_WithAndWhereOneSideIsFalse_MatchesNothingWithoutReadingTheOtherSide()
        {
            string? name = null;

            Assert.That(Render(_items.Where(item => name != null && item.Name == name.Trim())), Is.EqualTo("?fq=(*:* -(*:*))&q=*:*&indent=false"));
        }

        [Test]
        public void Where_WithContainsOnAList_MatchesAnyOfTheValues()
        {
            var ids = new List<string> { "1", "2", "2" };

            Assert.That(Render(_items.Where(item => ids.Contains(item.Id))), Is.EqualTo("?fq=(id:1 OR id:2)&q=*:*&indent=false"));
        }

        [Test]
        public void Where_WithContainsOnAnArray_MatchesAnyOfTheValues()
        {
            var statuses = new[] { CatalogStatus.Draft, CatalogStatus.Sold };

            Assert.That(Render(_items.Where(item => statuses.Contains(item.Status))), Is.EqualTo("?fq=(status_i:1 OR status_i:2)&q=*:*&indent=false"));
        }

        [Test]
        public void Where_WithContainsOnAListWithNull_AlsoMatchesMissingValues()
        {
            var names = new[] { "Bike", null };

            Assert.That(Render(_items.Where(item => names.Contains(item.Name))), Is.EqualTo("?fq=(name_s:Bike OR (*:* -(name_s:*)))&q=*:*&indent=false"));
        }

        [Test]
        public void Where_WithContainsOnAnEmptyList_MatchesNothing()
        {
            var ids = new List<string>();

            Assert.That(Render(_items.Where(item => ids.Contains(item.Id))), Is.EqualTo("?fq=(*:* -(*:*))&q=*:*&indent=false"));
        }

        [Test]
        public void Where_WithSomethingSolrCantDo_ThrowsNotSupportedExceptionThatSuggestsRaw()
        {
            Assert.Multiple(() =>
            {
                var contains = Assert.Throws<NotSupportedException>(() => _items.Where(item => item.Name!.Contains("ik")));
                var length = Assert.Throws<NotSupportedException>(() => _items.Where(item => item.Name!.Length > 3));
                Assert.That(contains?.Message, Does.Contain("Contains").And.Contain("Raw"));
                Assert.That(length?.Message, Does.Contain("Length").And.Contain("Raw"));
            });
        }

        [TestCaseSource(nameof(UnsupportedPredicates))]
        public void Where_WithAPatternSolrCantDo_ThrowsNotSupportedExceptionRightAway(Expression<Func<CatalogItem, bool>> predicate)
        {
            Assert.Throws<NotSupportedException>(() => _items.Where(predicate));
        }

        private static IEnumerable<TestCaseData> UnsupportedPredicates()
        {
            yield return Unsupported(item => (item.Price > 5) == true, "a comparison compared with true");
            yield return Unsupported(item => string.IsNullOrEmpty(item.Name), "IsNullOrEmpty");
            yield return Unsupported(item => item.Price > item.Quantity, "two fields compared");
            yield return Unsupported(item => item.Size > CatalogSize.Small, "enum saved by name compared by size");
            yield return Unsupported(item => item.StatusName <= CatalogStatus.Sold, "nullable enum saved by name compared by size");
            yield return Unsupported(item => item.Name == item.Description, "two text fields compared");
            yield return Unsupported(item => item.Name!.EndsWith("e"), "EndsWith");
            yield return Unsupported(item => item.Name!.ToLower() == "bike", "a method on a field");
            yield return Unsupported(item => item.Tags!.Count > 1, "the size of a list");
            yield return Unsupported(item => item.Price!.Value + 1 > 5, "arithmetic on a field");
            yield return Unsupported(item => item.Created.Year == 2026, "part of a date");
            yield return Unsupported(item => item.Parts!.Count() > 1, "counting nested documents");
            yield return Unsupported(item => item.Parts!.First().Price > 1, "the first nested document");
            yield return Unsupported(item => (item.Active ? item.Price : item.Quantity) > 1, "a conditional");
            yield return Unsupported(item => item.Parts!.Any(part => part.Name!.Contains("x")), "Contains inside Any");
        }

        private static TestCaseData Unsupported(Expression<Func<CatalogItem, bool>> predicate, string name)
        {
            return new TestCaseData(predicate).SetArgDisplayNames(name);
        }

        [Test]
        public void Where_WhenCalledTwiceAndWithASolrCoreQuery_SendsEachAsItsOwnFilter()
        {
            var query = _items
                .Where(item => item.Price > 5)
                .Where(new Raw("name_s:Bike^2"));

            Assert.That(Render(query), Is.EqualTo("?fq=price_d:{\"5\" TO *]&fq=name_s:Bike^2&q=*:*&indent=false"));
        }

        [Test]
        public void Search_WhenCalledTwice_SendsBothAsTheMainQuery()
        {
            var query = _items
                .Search(item => item.Name == "Bike")
                .Search(new ByField(nameof(CatalogItem.Description), "red"));

            Assert.That(Render(query), Is.EqualTo("?q=(name_s:Bike AND Description:red)&indent=false"));
        }

        [Test]
        public void OrderBy_WithThenByDescending_SortsByBothFields()
        {
            var query = _items
                .OrderBy(item => item.Price)
                .ThenByDescending(item => item.Name);

            Assert.That(Render(query), Is.EqualTo("?q=*:*&indent=false&sort=exists(price_d) asc,price_d asc,exists(name_s) desc,name_s desc"));
        }

        [Test]
        public void OrderBy_WhenTheFieldIsNeverNull_SortsOnTheValueAlone()
        {
            var query = _items
                .OrderBy(item => item.Created)
                .ThenByDescending(item => item.Active)
                .ThenBy(item => item.Quantity!.Value)
                .ThenBy(item => item.Id);

            Assert.That(Render(query), Is.EqualTo("?q=*:*&indent=false&sort=created_dt asc,active_b desc,exists(quantity_i) asc,quantity_i asc,id asc"));
        }

        [Test]
        public void OrderBy_WhenCalledAgain_ReplacesTheSort()
        {
            var query = _items
                .OrderBy(item => item.Price)
                .OrderByDescending(item => item.Created);

            Assert.That(Render(query), Is.EqualTo("?q=*:*&indent=false&sort=created_dt desc"));
        }

        [Test]
        public void OrderBy_WithSomethingOtherThanAProperty_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => _items.OrderBy(item => item.Name!.Length));
        }

        [Test]
        public void SkipAndTake_WhenCalled_SendStartAndRows()
        {
            var query = _items.Query().Skip(40).Take(20);

            Assert.That(Render(query), Is.EqualTo("?q=*:*&rows=20&start=40&indent=false"));
        }

        [Test]
        public void Where_WhenAQueryIsReused_LeavesTheOriginalAlone()
        {
            var bikes = _items.Where(item => item.Name == "Bike");

            var cheapBikes = bikes.Where(item => item.Price < 5).OrderBy(item => item.Price).Take(5);

            Assert.Multiple(() =>
            {
                Assert.That(Render(bikes), Is.EqualTo("?fq=name_s:Bike&q=*:*&indent=false"));
                Assert.That(Render(cheapBikes), Is.EqualTo("?fq=name_s:Bike&fq=price_d:[* TO \"5\"}&q=*:*&rows=5&indent=false&sort=exists(price_d) asc,price_d asc"));
            });
        }

        [Test]
        public async Task ToListAsync_WhenCalled_ReturnsTheDocuments()
        {
            var items = await _items.Where(item => item.Name!.StartsWith("B")).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(items.Select(item => item.Name), Is.EqualTo(new[] { "Bike", "Bell" }));
                Assert.That(_handler.Requests.Single().Uri, Is.EqualTo(new Uri("http://solr:8983/solr/items/select")));
                Assert.That(_handler.Requests.Single().Content, Does.Contain("fq=name_s%3AB%2A&"));
            });
        }

        [Test]
        public async Task CountAsync_WhenCalled_AsksForNoRowsAndReturnsNumFound()
        {
            var count = await _items.Where(item => item.Active).CountAsync();

            Assert.Multiple(() =>
            {
                Assert.That(count, Is.EqualTo(2));
                Assert.That(_handler.Requests.Single().Content, Does.Contain("rows=0&"));
            });
        }

        [Test]
        public async Task FirstOrDefaultAsync_WhenCalled_AsksForOneRow()
        {
            var first = await _items.OrderBy(item => item.Name).FirstOrDefaultAsync();

            Assert.Multiple(() =>
            {
                Assert.That(first?.Id, Is.EqualTo("1"));
                Assert.That(_handler.Requests.Single().Content, Does.Contain("rows=1&"));
            });
        }

        [Test]
        public async Task AnyAsync_WhenNothingMatches_ReturnsFalse()
        {
            _handler.ResponseContent = "{\"response\":{\"numFound\":0,\"start\":0,\"docs\":[]}}";

            Assert.That(await _items.Where(item => item.Name == "Unicycle").AnyAsync(), Is.False);
        }

        [Test]
        public async Task ToListAsync_WhenTheTypeHasADefaultQuery_AppliesItUnlessIgnored()
        {
            var softItems = _provider.GetRequiredService<ISolrRepository<string, StandardSoftDeleteItem>>();

            await softItems.Where(item => item.Name == "Bike").ToListAsync();
            await softItems.Where(item => item.Name == "Bike").IgnoreDefaultQueries().ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(_handler.Requests[0].Content, Does.Contain("fq=active_b%3Atrue"));
                Assert.That(_handler.Requests[1].Content, Does.Not.Contain("active_b"));
            });
        }

        [Test]
        public async Task ToQueryBuilder_WhenPassedToGetAsync_SendsTheSameQuery()
        {
            var query = _items.Where(item => item.Name == "Bike").Take(5);

            await _items.GetAsync(query.ToQueryBuilder());
            await query.ToListAsync();

            Assert.That(_handler.Requests[0].Content, Is.EqualTo(_handler.Requests[1].Content));
        }

        [Test]
        public async Task AsAsyncEnumerable_WhenThereAreSeveralPages_FollowsTheCursorToTheEnd()
        {
            _handler.QueuedResponses.Enqueue(Page("A1", "1", "2"));
            _handler.QueuedResponses.Enqueue(Page("A2", "3", "4"));
            _handler.QueuedResponses.Enqueue(Page("A3", "5"));

            var ids = await ReadAllAsync(_items.Where(item => item.Active).OrderBy(item => item.Price).AsAsyncEnumerable(pageSize: 2));

            Assert.Multiple(() =>
            {
                Assert.That(ids, Is.EqualTo(new[] { "1", "2", "3", "4", "5" }));
                Assert.That(_handler.Requests.Select(ReadCursorMark), Is.EqualTo(new[] { "*", "A1", "A2" }));
                Assert.That(ReadParameters(_handler.Requests[0]), Does.Contain("&sort=exists(price_d) asc,price_d asc,id asc&").And.Contain("&rows=2&").And.Contain("fq=active_b:true"));
            });
        }

        [Test]
        public async Task AsAsyncEnumerable_WhenTheLastPageIsFull_StopsWhenTheCursorStopsMoving()
        {
            _handler.QueuedResponses.Enqueue(Page("A1", "1", "2"));
            _handler.QueuedResponses.Enqueue(Page("A1"));

            var ids = await ReadAllAsync(_items.Query().AsAsyncEnumerable(pageSize: 2));

            Assert.Multiple(() =>
            {
                Assert.That(ids, Is.EqualTo(new[] { "1", "2" }));
                Assert.That(_handler.Requests, Has.Count.EqualTo(2));
            });
        }

        [Test]
        public async Task AsAsyncEnumerable_WithoutASort_SortsByRelevanceThenId()
        {
            _handler.ResponseContent = Page("A1");

            await ReadAllAsync(_items.AsAsyncEnumerable());

            Assert.That(ReadParameters(_handler.Requests.Single()), Does.Contain("&sort=score desc,id asc&").And.Contain("&rows=1000&"));
        }

        [Test]
        public async Task AsAsyncEnumerable_WhenTheSortAlreadyHasTheId_LeavesTheSortAlone()
        {
            _handler.ResponseContent = Page("A1");

            await ReadAllAsync(_items.OrderByDescending(item => item.Id).AsAsyncEnumerable());

            Assert.That(ReadParameters(_handler.Requests.Single()), Does.Contain("&sort=id desc&"));
        }

        [Test]
        public async Task AsAsyncEnumerable_WithTake_StopsAfterThatManyDocuments()
        {
            _handler.QueuedResponses.Enqueue(Page("A1", "1", "2"));
            _handler.QueuedResponses.Enqueue(Page("A2", "3"));

            var ids = await ReadAllAsync(_items.Query().Take(3).AsAsyncEnumerable(pageSize: 2));

            Assert.Multiple(() =>
            {
                Assert.That(ids, Is.EqualTo(new[] { "1", "2", "3" }));
                Assert.That(_handler.Requests, Has.Count.EqualTo(2));
                Assert.That(ReadParameters(_handler.Requests[1]), Does.Contain("&rows=1&"));
            });
        }

        [Test]
        public void AsAsyncEnumerable_WithSkip_ThrowsInvalidOperationException()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => _items.Query().Skip(10).AsAsyncEnumerable());

            Assert.That(exception?.Message, Does.Contain("Skip"));
        }

        [Test]
        public void FacetBy_WithTermsRangeAndQueryFacets_SendsThemAsOneJsonFacet()
        {
            var query = _items.Query()
                .FacetBy(item => item.Name, limit: 5)
                .FacetByRange(item => item.Price, 0, 100, 25)
                .FacetByQuery("cheap", item => item.Price < 10);

            Assert.That(Render(query), Is.EqualTo($"?q=*:*&indent=false&{ExpectedFacets}"));
        }

        [Test]
        public void FacetByRange_WithDates_SendsSolrDatesAndTheGap()
        {
            var query = _items.Query().FacetByRange(item => item.Created, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc), "+1MONTH");

            Assert.That(Render(query), Is.EqualTo($"?q=*:*&indent=false&{ExpectedDateFacet}"));
        }

        [Test]
        public void FacetBy_WhenTheSameFieldIsUsedTwice_ThrowsArgumentException()
        {
            var query = _items.Query().FacetBy(item => item.Price);

            Assert.Throws<ArgumentException>(() => query.FacetByRange(item => item.Price, 0, 100, 25));
        }

        [Test]
        public void FacetBy_WithSubFacets_NestsThemInsideTheFacet()
        {
            var query = _items.Query().FacetBy(item => item.Name, subFacets: name => name
                .FacetByRange(item => item.Price, 0, 100, 50)
                .FacetByQuery("cheap", item => item.Price < 10));

            Assert.That(Render(query), Is.EqualTo($"?q=*:*&indent=false&{ExpectedSubFacets}"));
        }

        [Test]
        public void FacetStat_WithAnExcludeTagAndInsideABucket_SendsTheStatsSolrCanRun()
        {
            var query = _items.Query()
                .FacetStat(item => item.Price, FacetStatistic.Minimum, excludeTag: "price")
                .FacetBy(item => item.Name, subFacets: name => name
                    .FacetStat(item => item.Price, FacetStatistic.Average)
                    .FacetStat(item => item.Tags, FacetStatistic.DistinctCount, name: "tagCount"));

            Assert.That(Render(query), Is.EqualTo($"?q=*:*&indent=false&{ExpectedStats}"));
        }

        [Test]
        public void FacetStat_InASpotSolrCantRun_ThrowsBeforeSending()
        {
            var withSubFacets = new StatFacet("total", FacetStatistic.Sum, "price_d") { SubFacets = new[] { new TermsFacet("names", "name_s") } };

            Assert.Multiple(() =>
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => new StatFacet("odd", (FacetStatistic)99, "price_d"));
                Assert.Throws<ArgumentException>(() => new StatFacet("empty", FacetStatistic.Sum, string.Empty));
                Assert.Throws<InvalidOperationException>(() => _items.Query().Facet(withSubFacets).ToQueryBuilder().Render(new Builder()));
                Assert.Throws<ArgumentException>(() => _items.Query().FacetStat(item => item.Price, FacetStatistic.Sum).FacetStat(item => item.Price, FacetStatistic.Sum));
            });
        }

        [Test]
        public void FacetBy_WhenTwoSubFacetsHaveTheSameName_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => _items.Query().FacetBy(item => item.Name, subFacets: name => name
                .FacetBy(item => item.Price)
                .FacetByRange(item => item.Price, 0, 100, 50)));
        }

        [Test]
        public async Task ToResponseAsync_WithSubFacets_ReturnsTheResultsInsideEachBucket()
        {
            _handler.ResponseContent = SubFacetResponse;

            var response = await _items.Query().FacetBy(item => item.Name, subFacets: name => name.FacetByRange(item => item.Price, 0, 100, 50)).Take(0).ToResponseAsync();

            var bike = response.GetBuckets(item => item.Name)[0];
            var bell = response.GetBuckets(item => item.Name)[1];
            Assert.Multiple(() =>
            {
                Assert.That(bike.Facets.GetBuckets(nameof(CatalogItem.Price)), Is.EqualTo(new[] { new FacetBucket("0.0", 1), new FacetBucket("50.0", 1) }));
                Assert.That(bike.Facets.GetCount("cheap"), Is.EqualTo(1));
                Assert.That(bell, Is.EqualTo(new FacetBucket("Bell", 1)));
                Assert.That(bell.Facets.GetBuckets(nameof(CatalogItem.Price)), Is.Empty);
                Assert.That(response.Facets.GetBuckets(nameof(CatalogItem.Name)), Has.Count.EqualTo(2));
            });
        }

        [Test]
        public async Task ToResponseAsync_WithFacets_ReturnsTheBucketsAndCounts()
        {
            _handler.ResponseContent = FacetResponse;

            var response = await _items.Query().FacetBy(item => item.Name).FacetByRange(item => item.Price, 0, 100, 25).FacetByQuery("cheap", item => item.Price < 10).Take(0).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.Facets.Count, Is.EqualTo(2));
                Assert.That(response.GetBuckets(item => item.Name), Is.EqualTo(new[] { new FacetBucket("Bike", 1), new FacetBucket("Bell", 1) }));
                Assert.That(response.GetBuckets(item => item.Price), Is.EqualTo(new[] { new FacetBucket("0.0", 2) }));
                Assert.That(response.Facets.GetCount("cheap"), Is.EqualTo(1));
                Assert.That(response.GetBuckets(item => item.Tags), Is.Empty);
            });
        }

        [Test]
        public async Task ToResponseAsync_WithoutFacets_ReturnsEmptyFacets()
        {
            var response = await _items.Query().ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.Facets.Count, Is.Zero);
                Assert.That(response.Facets.GetBuckets(nameof(CatalogItem.Name)), Is.Empty);
            });
        }

        [Test]
        public void Where_WithATag_SendsATaggedFilter()
        {
            var query = _items.Where(item => item.Name == "Bike", tag: "name").Where(item => item.Price > 5);

            Assert.That(Render(query), Is.EqualTo("?fq={!tag=name}name_s:Bike&fq=price_d:{\"5\" TO *]&q=*:*&indent=false"));
        }

        [Test]
        public void FacetBy_WithExcludeTag_TellsSolrToIgnoreThatFilter()
        {
            var query = _items.Query().FacetBy(item => item.Name, excludeTag: "name");

            Assert.That(Render(query), Is.EqualTo($"?q=*:*&indent=false&{ExpectedExcludedFacet}"));
        }

        [TestCase("a}b")]
        [TestCase("two words")]
        [TestCase("")]
        public void Where_WithATagSolrCouldMisread_ThrowsArgumentException(string tag)
        {
            Assert.Multiple(() =>
            {
                Assert.Throws<ArgumentException>(() => _items.Where(item => item.Active, tag));
                Assert.Throws<ArgumentException>(() => _items.Query().FacetBy(item => item.Name, excludeTag: tag));
            });
        }

        [Test]
        public void Highlight_WhenCalled_SendsTheHighlightingParameters()
        {
            var query = _items
                .Search(item => item.Description == "red")
                .Highlight(item => item.Description, snippets: 2)
                .Highlight(item => item.Name, fragmentSize: 50)
                .Highlight(item => item.Name, fragmentSize: 200);

            Assert.That(Render(query), Is.EqualTo($"?q=Description:red&indent=false&{ExpectedHighlight}"));
        }

        [Test]
        public async Task ToResponseAsync_WithHighlighting_SendsEachSettingSeparatelyAndReturnsSnippets()
        {
            _handler.ResponseContent = HighlightResponse;

            var response = await _items.Search(item => item.Name == "Red").Highlight(item => item.Name).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(ReadParameters(_handler.Requests.Single()), Does.Contain("&hl=true&hl.method=unified&hl.requireFieldMatch=true&hl.fragsizeIsMinimum=false&hl.encoder=html&hl.fl=name_s&"));
                Assert.That(response.GetSnippets("1", item => item.Name), Is.EqualTo(new[] { "<em>Red</em> Bike" }));
                Assert.That(response.GetSnippets("1", nameof(CatalogItem.Name)), Is.EqualTo(new[] { "<em>Red</em> Bike" }));
                Assert.That(response.GetSnippets("1", item => item.Description), Is.Empty);
                Assert.That(response.GetSnippets("2", item => item.Name), Is.Empty);
            });
        }

        [Test]
        public void HL_WithNoFields_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new HL(Array.Empty<HighlightField>()));
        }

        [Test]
        public void GroupBy_WhenCalled_SendsTheGroupingParameters()
        {
            var query = _items.OrderBy(item => item.Price).GroupBy(item => item.Name, perGroup: 3).Take(5);

            Assert.That(query.ToQueryBuilder().Render(new Builder()), Is.EqualTo("?q=*:*&rows=5&indent=false&sort=exists(price_d) asc,price_d asc&group=true&group.field=name_s&group.limit=3&group.ngroups=true&facet=true"));
        }

        [Test]
        public async Task GroupBy_ToListAsync_ReadsTextNumbersAndMissingValues()
        {
            _handler.ResponseContent = GroupResponse;

            var groups = await _items.Query().GroupBy(item => item.Name).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(groups.Select(group => group.Value), Is.EqualTo(new[] { "Bike", "5.0", null }));
                Assert.That(groups.Select(group => group.DocList.NumFound), Is.EqualTo(new[] { 2, 1, 1 }));
                Assert.That(groups[0].DocList.Docs.Single().Id, Is.EqualTo("1"));
            });
        }

        [Test]
        public async Task GroupBy_CountAsync_AsksForNoGroupsAndReturnsTheGroupCount()
        {
            _handler.ResponseContent = GroupResponse;

            var count = await _items.Query().GroupBy(item => item.Name).CountAsync();

            Assert.Multiple(() =>
            {
                Assert.That(count, Is.EqualTo(3));
                Assert.That(ReadParameters(_handler.Requests.Single()), Does.Contain("&rows=0&"));
            });
        }

        [Test]
        public async Task GetGroups_WithThePropertyName_FindsTheSolrField()
        {
            _handler.ResponseContent = GroupResponse;

            var response = await _items.GetAsync(new QueryBuilder(new Group(nameof(CatalogItem.Name))));

            Assert.Multiple(() =>
            {
                Assert.That(response.GetGroups(nameof(CatalogItem.Name)).Matches, Is.EqualTo(4));
                Assert.That(response.GetGroups(nameof(CatalogItem.Price)).Groups, Is.Empty);
            });
        }

        [Test]
        public void SearchNearest_WhenCalled_SendsAKnnQueryWithTheVectorInV()
        {
            var query = _items.Where(item => item.Active).SearchNearest(item => item.Tags, new[] { 1f, 0.5f, -0.25f }, topK: 3);

            Assert.That(Render(query), Is.EqualTo("?fq=active_b:true&q={!knn f=tags_ss topK=3 v='[1,0.5,-0.25]'}&indent=false"));
        }

        [Test]
        public void SearchSimilar_WhenCalled_SendsAnMltQueryWithTheIdInV()
        {
            var query = _items.Where(item => item.Active).SearchSimilar(@"it's a\b", item => item.Name, item => item.Tags);

            Assert.That(Render(query), Is.EqualTo(@"?fq=active_b:true&q={!mlt qf=name_s,tags_ss mintf=1 mindf=1 v='it\'s a\\b'}&indent=false"));
        }

        [Test]
        public void MoreLikeThis_WithSettings_SendsThemAndTranslatesPropertyNames()
        {
            var query = new QueryBuilder(new Q(new MoreLikeThis(42, new[] { nameof(Item.Name), "description_t" }, minimumTermFrequency: 2, minimumDocumentFrequency: 3)));

            Assert.That(query.Render(new Builder(new Dictionary<string, string> { [nameof(Item.Name)] = "name_s" })), Is.EqualTo("?q={!mlt qf=name_s,description_t mintf=2 mindf=3 v='42'}&indent=false"));
        }

        [Test]
        public void Boost_InASearch_WrapsThatPartAndAddsTheBoost()
        {
            var query = _items.Search(item => Solr.Boost(item.Name == "Bike" && item.Price < 5, 2.5) || item.Active);

            Assert.That(Render(query), Is.EqualTo(@"?q=((name_s:Bike AND price_d:[* TO ""5""})^2.5 OR active_b:true)&indent=false"));
        }

        [Test]
        public void Boost_WithAChildCondition_WrapsTheParentQuery()
        {
            var query = _items.Search(item => Solr.Boost(item.Parts!.Any(part => part.Price > 5), 0.5));

            Assert.That(Render(query), Does.StartWith("?q=({!parent which=").And.Contains("'})^0.5&"));
        }

        [TestCase(-1)]
        [TestCase(double.NaN)]
        public void Boost_WithANegativeOrMissingNumber_ThrowsArgumentOutOfRangeException(double boost)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _items.Search(item => Solr.Boost(item.Active, boost)));
        }

        [Test]
        public void Boost_WhenRunAsCSharp_ReturnsTheConditionUnchanged()
        {
            Expression<Func<CatalogItem, bool>> predicate = item => Solr.Boost(item.Active, 2);
            var compiled = predicate.Compile();

            Assert.Multiple(() =>
            {
                Assert.That(compiled(new CatalogItem { Active = true }), Is.True);
                Assert.That(compiled(new CatalogItem { Active = false }), Is.False);
            });
        }

        [Test]
        public void Boost_InQueryBuilderOnAGermanMachine_WritesTheNumberWithADot()
        {
            var culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");

                var rendered = new ByField("name_s", "Bike").Boost(1.25).Render(new Builder());

                Assert.That(rendered, Is.EqualTo("name_s:Bike^1.25"));
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }

        [Test]
        public void IncludeChildren_WithAFilterAndLimit_AddsAChildTransformerAndItsFilterParameter()
        {
            var query = _items.Where(item => item.Active).IncludeChildren(item => item.Parts, part => part.Name == "it's" || part.Price < 20, limit: 3);

            Assert.That(Render(query), Is.EqualTo(
                @"?fl=*,[child childFilter=$solrcore.children.parts limit=3]&fq=active_b:true&q=*:*&indent=false&solrcore.children.parts=+_nest_path_:""/parts"" +(name_s:it's OR price_d:[* TO ""20""})"));
        }

        [Test]
        public void IncludeChildren_WithoutAFilter_ReturnsOnlyThatPropertysChildren()
        {
            var query = _items.IncludeChildren(item => item.Parts);

            Assert.That(Render(query), Is.EqualTo(@"?fl=*,[child childFilter=$solrcore.children.parts limit=-1]&q=*:*&indent=false&solrcore.children.parts=_nest_path_:""/parts"""));
        }

        [Test]
        public void IncludeChildren_CalledTwiceForTheSameProperty_KeepsTheLastCall()
        {
            var query = _items.IncludeChildren(item => item.Parts, limit: 1).IncludeChildren(item => item.Parts, limit: 2);

            Assert.That(Render(query), Does.StartWith("?fl=*,[child childFilter=$solrcore.children.parts limit=2]&"));
        }

        [Test]
        public async Task IncludeChildren_WithScores_KeepsTheScoreAndTheChildren()
        {
            _handler.ResponseContent = ScoredResponse;

            await _items.IncludeChildren(item => item.Parts).ToScoredListAsync();

            Assert.That(Uri.UnescapeDataString(_handler.Requests.Single().Content.Replace('+', ' ')), Does.Contain("fl=*,score,[child childFilter=$solrcore.children.parts limit=-1]"));
        }

        [Test]
        public void IncludeChildren_WithAPropertyOfValues_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => _items.IncludeChildren(item => item.Tags));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void IncludeChildren_WithALimitBelowOne_ThrowsArgumentOutOfRangeException(int limit)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _items.IncludeChildren(item => item.Parts, limit: limit));
        }

        [Test]
        public void IncludeChildren_WithASortOnTheProperty_SortsTheChildrenWithASubquery()
        {
            var query = _items.IncludeChildren(item => item.Parts!.Where(part => part.Price < 20).OrderBy(part => part.Price).ThenByDescending(part => part.Name).Skip(1).Take(3));

            Assert.That(Render(query), Is.EqualTo(
                @"?fl=*,parts:[subquery]&q=*:*&indent=false&parts.q={!term f=_root_ v=$row.id}&parts.fq=+_nest_path_:""/parts"" +(price_d:[* TO ""20""})&parts.fl=*&parts.rows=3&parts.start=1"
                + "&parts.sort=exists(price_d) asc,price_d asc,exists(name_s) desc,name_s desc,_docid_ asc"));
        }

        [Test]
        public void IncludeChildren_WithASortAndNoTake_AsksForTheMostChildrenASubqueryReturns()
        {
            var query = _items.IncludeChildren(item => item.Parts!.OrderByDescending(part => part.Name));

            Assert.That(Render(query), Does.Contain("&parts.fq=_nest_path_:\"/parts\"&parts.fl=*&parts.rows=10000&parts.sort=exists(name_s) desc,name_s desc,_docid_ asc"));
        }

        [Test]
        public void IncludeChildren_WithWhereAndTakeButNoSort_KeepsTheChildTransformer()
        {
            var query = _items.IncludeChildren(item => item.Parts!.Where(part => part.Name == "Bell").Take(2), part => part.Price < 20, limit: 5);

            Assert.That(Render(query), Is.EqualTo(
                @"?fl=*,[child childFilter=$solrcore.children.parts limit=2]&q=*:*&indent=false&solrcore.children.parts=+_nest_path_:""/parts"" +(price_d:[* TO ""20""} AND name_s:Bell)"));
        }

        [Test]
        public void IncludeChildren_WithAnOrFilterAndAWhere_KeepsTheOrTogether()
        {
            var query = _items.IncludeChildren(item => item.Parts!.Where(part => part.Price < 20).OrderBy(part => part.Price), part => part.Name == "a" || part.Name == "b");

            Assert.That(Render(query), Does.Contain(@"&parts.fq=+_nest_path_:""/parts"" +((name_s:a OR name_s:b) AND price_d:[* TO ""20""})&"));
        }

        [Test]
        public void IncludeChildren_WithASortThenAnotherOrderBy_SortsByTheLastOrderBy()
        {
            var query = _items.IncludeChildren(item => item.Parts!.OrderBy(part => part.Price).OrderBy(part => part.Name));

            Assert.That(Render(query), Does.EndWith("&parts.sort=exists(name_s) asc,name_s asc,_docid_ asc"));
        }

        [Test]
        public void IncludeChildren_WithASortedPropertyAndAnUnsortedOne_UsesBothTransformers()
        {
            var query = _items.IncludeChildren(item => item.Parts!.OrderBy(part => part.Price)).IncludeChildren(item => item.Accessories);

            Assert.That(Render(query), Does.StartWith("?fl=*,parts:[subquery],[child childFilter=$solrcore.children.accessories limit=-1]&"));
        }

        [Test]
        public void IncludeChildren_WithAMethodSolrCantRun_ThrowsNotSupportedException()
        {
            Assert.Multiple(() =>
            {
                Assert.Throws<NotSupportedException>(() => _items.IncludeChildren(item => item.Parts!.Distinct()));
                Assert.Throws<NotSupportedException>(() => _items.IncludeChildren(item => item.Parts!.Take(2).Where(part => part.Price < 20)));
                Assert.Throws<NotSupportedException>(() => _items.IncludeChildren(item => item.Parts!.Skip(1).OrderBy(part => part.Price)));
                Assert.Throws<NotSupportedException>(() => _items.IncludeChildren(item => item.Parts!.Where((part, index) => index > 1)));
            });
        }

        [Test]
        public void IncludeChildren_WithATakeBelowOneOrANegativeSkip_ThrowsArgumentOutOfRangeException()
        {
            Assert.Multiple(() =>
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => _items.IncludeChildren(item => item.Parts!.Take(0)));
                Assert.Throws<ArgumentOutOfRangeException>(() => _items.IncludeChildren(item => item.Parts!.Skip(-1)));
            });
        }

        [Test]
        public void SearchSimilar_WithNoProperties_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => _items.SearchSimilar("1"));
        }

        [TestCase(0, 1)]
        [TestCase(1, 0)]
        public void MoreLikeThis_WithAFrequencyBelowOne_ThrowsArgumentOutOfRangeException(int minimumTermFrequency, int minimumDocumentFrequency)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new MoreLikeThis("1", new[] { "description_t" }, minimumTermFrequency, minimumDocumentFrequency));
        }

        [TestCase(new float[0])]
        [TestCase(new[] { 1f, float.NaN })]
        [TestCase(new[] { float.PositiveInfinity })]
        public void Knn_WithAnEmptyOrNonFiniteVector_ThrowsArgumentException(float[] vector)
        {
            Assert.Throws<ArgumentException>(() => new Knn("embedding_v3", vector));
        }

        [Test]
        public void Where_WithAnyOnChildDocuments_SendsAParentQueryThatWorksNextToOtherClauses()
        {
            var query = _items.Where(item => item.Active && item.Parts!.Any(part => part.Price > 100));

            Assert.That(Render(query), Is.EqualTo(ExpectedAnyFilter));
        }

        [Test]
        public void Where_WithAQuoteInsideAny_EscapesItForSolr()
        {
            var query = _items.Where(item => item.Parts!.Any(part => part.Name == "O'Brien"));

            Assert.That(Render(query), Is.EqualTo(ExpectedQuotedAnyFilter));
        }

        [Test]
        public void Where_WithAllAndPlainAny_SendsTheMatchingParentQueries()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Render(_items.Where(item => item.Parts!.All(part => part.Price < 10))), Is.EqualTo(ExpectedAllFilter));
                Assert.That(Render(_items.Where(item => item.Parts!.Any())), Is.EqualTo(ExpectedPlainAnyFilter));
            });
        }

        [Test]
        public void Where_WithANullCheckOnChildDocuments_AsksWhetherThereAreAnyChildren()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Render(_items.Where(item => item.Parts != null)), Is.EqualTo(ExpectedPlainAnyFilter));
                Assert.That(Render(_items.Where(item => item.Parts == null)), Is.EqualTo(ExpectedNoChildrenFilter));
                Assert.That(Render(_items.Where(item => item.Tags != null)), Is.EqualTo("?fq=tags_ss:*&q=*:*&indent=false"));
            });
        }

        [Test]
        public void Where_WithAnyThatSolrCantDo_ThrowsNotSupportedException()
        {
            Assert.Multiple(() =>
            {
                Assert.Throws<NotSupportedException>(() => _items.Where(item => item.Parts!.Any(part => part.Price > item.Price)));
                Assert.Throws<NotSupportedException>(() => _items.Where(item => item.Tags!.Any(tag => tag == "red")));
                Assert.Throws<NotSupportedException>(() => _items.Where(item => item.Parts!.Any(part => item.Parts!.Any())));
            });
        }

        [Test]
        public void Select_WithPropertiesOnly_AsksSolrForJustThoseFields()
        {
            var query = _items.Where(item => item.Active).Select(item => new { item.Name, Total = item.Price * 2, item.Tags });

            Assert.That(query.ToQueryBuilder().Render(new Builder()), Is.EqualTo("?fl=name_s,price_d,tags_ss&fq=active_b:true&q=*:*&indent=false"));
        }

        [Test]
        public void Select_WhenItNeedsTheWholeDocument_AsksForEveryField()
        {
            Assert.Multiple(() =>
            {
                Assert.That(_items.Select(item => Describe(item)).ToQueryBuilder().Render(new Builder()), Is.EqualTo("?q=*:*&indent=false"));
                Assert.That(_items.Select(item => item.Parts).ToQueryBuilder().Render(new Builder()), Is.EqualTo("?q=*:*&indent=false"));
                Assert.That(_items.Select(item => 1).ToQueryBuilder().Render(new Builder()), Is.EqualTo("?fl=id&q=*:*&indent=false"));
            });
        }

        [Test]
        public async Task Select_ToListAsync_RunsTheSelectorOnEachDocument()
        {
            var names = await _items.Query().Select(item => item.Name!.ToUpperInvariant()).ToListAsync();

            Assert.That(names, Is.EqualTo(new[] { "BIKE", "BELL" }));
        }

        [Test]
        public async Task Select_AsAsyncEnumerable_PagesWithTheFieldList()
        {
            _handler.ResponseContent = Page("A1", "1");

            var ids = new List<string>();
            await foreach (var id in _items.Select(item => item.Id).AsAsyncEnumerable())
            {
                ids.Add(id);
            }

            Assert.Multiple(() =>
            {
                Assert.That(ids, Is.EqualTo(new[] { "1" }));
                Assert.That(ReadParameters(_handler.Requests.Single()), Does.StartWith("fl=id&").And.Contain("cursorMark=*"));
            });
        }

        [Test]
        public async Task ToScoredListAsync_WhenCalled_AsksForTheScoreAndReturnsItWithEachDocument()
        {
            _handler.ResponseContent = ScoredResponse;

            var results = await _items.Search(item => item.Name == "Bike").ToScoredListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(ReadParameters(_handler.Requests.Single()), Does.StartWith("fl=*,score&"));
                Assert.That(results.Select(result => result.Document.Name), Is.EqualTo(new[] { "Bike", "Bell" }));
                Assert.That(results.Select(result => result.Score), Is.EqualTo(new[] { 2.5, 0.75 }));
            });
        }

        [Test]
        public void SpellCheck_WithProperties_AsksSolrToCheckTheCorrectionsInTheirFields()
        {
            var query = _items.Search(item => item.Name == "bkie").SpellCheck("bkie", item => item.Name, item => item.Description);

            Assert.That(Render(query), Does.EndWith("&spellcheck.maxCollationTries=10&spellcheck.collateParam.defType=edismax&spellcheck.collateParam.qf=name_s Description&spellcheck.collateParam.mm=100%"));
        }

        [Test]
        public void SpellCheck_CalledTwice_KeepsTheLastOne()
        {
            var query = _items.Search(item => item.Name == "bkie").SpellCheck("first", item => item.Name).SpellCheck("second", item => item.Name);

            Assert.That(Render(query), Does.Contain("&spellcheck.q=second&").And.Not.Contain("first"));
        }

        [Test]
        public void SpellCheck_WithoutProperties_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => _items.Search(item => item.Name == "bkie").SpellCheck("bkie"));
        }

        [Test]
        public async Task ToResponseAsync_WithASpellCheck_SendsTheTextAsOneParameterAndReadsTheResults()
        {
            _handler.ResponseContent = SpellCheckResponse;

            var response = await _items.Search(item => item.Name == "bkie").SpellCheck("bkie & helmt", item => item.Name).ToResponseAsync();

            var spellCheck = response.SpellCheck;
            Assert.Multiple(() =>
            {
                Assert.That(_handler.Requests.Single().Content, Does.Contain("&spellcheck.q=bkie+%5C%26+helmt&"));
                Assert.That(spellCheck.Corrections, Is.EqualTo(new[] { new SpellingCorrection("bike & helmet", 3), new SpellingCorrection("blue & helmet", 1) }));
                Assert.That(spellCheck.Suggestions.Select(suggestion => suggestion.Word), Is.EqualTo(new[] { "bkie", "helmt" }));
                Assert.That(spellCheck.Suggestions[0].Alternatives, Is.EqualTo(new[] { "bike", "blue" }));
                Assert.That(spellCheck.Suggestions[1].Alternatives, Is.EqualTo(new[] { "helmet" }));
            });
        }

        [Test]
        public async Task ToResponseAsync_WithASpellCheckOfYourOwn_UsesItsCountsAndThePropertyNames()
        {
            _handler.ResponseContent = SpellCheckResponse;

            await _items.Search(item => item.Name == "bkie").SpellCheck(new SpellCheck("bkie", new[] { nameof(CatalogItem.Name) }, corrections: 3, suggestionsPerWord: 2)).ToResponseAsync();

            Assert.That(ReadParameters(_handler.Requests.Single()), Does.Contain("&spellcheck.count=2&").And.Contain("&spellcheck.maxCollations=3&").And.Contain("&spellcheck.collateParam.qf=name_s&"));
        }

        private static string Page(string nextCursorMark, params string[] ids)
        {
            var documents = string.Join(",", ids.Select(id => $"{{\"id\":\"{id}\"}}"));
            return $"{{\"response\":{{\"numFound\":5,\"start\":0,\"docs\":[{documents}]}},\"nextCursorMark\":\"{nextCursorMark}\"}}";
        }

        private static async Task<List<string>> ReadAllAsync(IAsyncEnumerable<CatalogItem> items)
        {
            var ids = new List<string>();
            await foreach (var item in items)
            {
                ids.Add(item.Id);
            }

            return ids;
        }

        private static string ReadParameters(RecordedRequest request)
        {
            return Uri.UnescapeDataString(request.Content.Replace('+', ' '));
        }

        private static string ReadCursorMark(RecordedRequest request)
        {
            return ReadParameters(request).Split('&').Single(parameter => parameter.StartsWith("cursorMark=")).Substring("cursorMark=".Length);
        }

        private static TestCaseData Case(System.Linq.Expressions.Expression<Func<CatalogItem, bool>> predicate, string expectedFilter, string name)
        {
            return new TestCaseData(predicate, expectedFilter).SetArgDisplayNames(name);
        }

        private static string Describe(CatalogItem item)
        {
            return $"{item.Name} costs {item.Price}";
        }

        private static int GetQuantity()
        {
            return 3;
        }

        private static string Render(SolrQuery<string, CatalogItem> query)
        {
            return query.ToQueryBuilder().Render(new Builder());
        }
    }
}
