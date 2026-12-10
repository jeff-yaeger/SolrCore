namespace SolrCoreTests
{
    using SolrCore;
    using SolrCore.Facets;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    public class QueryBuilderTests
    {
        private const string ExpectedTaggedParentWhich =
            "?fq={!parent tag=parts which=\"*:* -_nest_path_:*\"}(+_nest_path_:\\/parts +name_s:Bell)&q=*:*&indent=false";

        private const string ExpectedJsonFacetQuery =
            "?q=*:*&indent=false&json.facet={\"names\":{\"type\":\"terms\",\"field\":\"name_s\",\"limit\":-1,\"refine\":true},\"active\":{\"type\":\"query\",\"q\":\"active_b:true\"}}";

        private Builder _builder = null!;
        private List<DefaultQuery> _defaultQueries = null!;
        private Dictionary<string, string> _translations = null!;

        [SetUp]
        public void Setup()
        {
            _translations = new Dictionary<string, string>
            {
                { "Name", "name_s" },
                { "Type", "type_i" },
                { "Price", "price_d" },
                { "Date", "date_dt" },
                { "Active", "active_b" }
            };
            _defaultQueries = new List<DefaultQuery> { new(QueryOperator.And, new ByField("Active", "true")) };
        }

        [Test]
        public void Render_WithOperatorsInsteadOfMethods_SendsTheSameQuery()
        {
            var date = new DateTime(2023, 4, 22, 12, 0, 0, DateTimeKind.Utc);
            var withMethods = new ByRange("Date", date.AddDays(-2).ToSolrValue(), date.ToSolrValue()).And(
                new ByField("Name", "Popsicles").And(
                    new ByField("Price", 5.0)).Boost(1.3).Or(
                    new ByField("Name", "Bicycles").And(
                        new ByField("Type", 3).Not())));

            var recent = new ByRange("Date", date.AddDays(-2), date);
            var popsicles = (new ByField("Name", "Popsicles") & new ByField("Price", 5.0)).Boost(1.3);
            var bicycles = new ByField("Name", "Bicycles") & !new ByField("Type", 3);
            var withOperators = recent & (popsicles | bicycles);

            Assert.That(
                new QueryBuilder(new Q(withOperators)).Render(new Builder(_translations)),
                Is.EqualTo(new QueryBuilder(new Q(withMethods)).Render(new Builder(_translations))));
        }

        [Test]
        public void Render_WhenCalled_ReturnsQueryString()
        {
            _builder = new Builder(_translations, _defaultQueries);

            var date = new DateTime(2023, 4, 22, 12, 0, 0);
            var queryBuilder = new QueryBuilder(
                new Q(new ByRange("Date", date.AddDays(-2).ToSolrValue(), date.ToSolrValue()).And(
                    new ByField("Name", "Popsicles").And(
                        new ByField("Price", 5.0)).Boost(1.3).Or(
                        new ByField("Name", "Bicycles").And(
                            new ByField("Type", 3).Not())))
                ),
                new FQ(new ByField("Price", "99.0")),
                new FQ(new ByField("Type", "1")),
                new FL(
                    new Fields("Name", "Price", "Random"),
                    new Child(
                        new ChildFilter(
                            new ByRange<ItemChild>(nameof(ItemChild.CreatedDate), "NOW-2DAYS", "NOW").Or(
                                new ByField<ItemChild>(nameof(ItemChild.Name), "Bob").And(
                                    new ByField<ItemChild>(nameof(ItemChild.Type), 15)))
                        ),
                        new Limit(10),
                        new Sort<ItemChild>(nameof(ItemChild.Price), SortDirection.Desc),
                        new FL(new Fields<ItemChild>(nameof(ItemChild.Price), nameof(ItemChild.Type)))
                    )
                ),
                new Sort("Name", SortDirection.Desc),
                new QOperator(QueryOperator.And),
                new Start(1),
                new Rows(10),
                new Indent(true),
                new SameOperatorQuery(
                    new ByField("id", "1"),
                    new ByField("id", "2")
                ),
                new SameOperatorQuery(
                    new ByField("id", "3"),
                    new ByField("id", "Cheese")
                )
            );

            var result = queryBuilder.Render(_builder);
            const string compare =
                "?fl=name_s,price_d,Random,[child childFilter=(child_createdDate_dt:[\"NOW-2DAYS\" TO \"NOW\"] OR (child_name_s:Bob AND child_type_i:15)) limit=10 sort=child_price_d desc fl=child_price_d,child_type_i]&fq=price_d:99.0&fq=type_i:1&fq=active_b:true&q.op=AND&q=(date_dt:[\"2023-04-20T12:00:00Z\" TO \"2023-04-22T12:00:00Z\"] AND ((name_s:Popsicles AND price_d:5)^1.3 OR (name_s:Bicycles AND  NOT type_i:3)))&rows=10&sort=name_s desc&start=1&indent=true&id:\"1\" id:\"2\"&id:\"3\" id:\"Cheese\"";

            Assert.That(result, Is.EqualTo(compare));
        }

        [Test]
        public void Render_WithAChildPropertyAndASort_SortsTheChildrenWithASubquery()
        {
            var translations = new Dictionary<string, string>(_translations) { { "Parts", "parts" } };
            var queryBuilder = new QueryBuilder(
                new Q(new ByField("Name", "Bike")),
                new FL(
                    new Fields("Name"),
                    new Child(
                        "Parts",
                        new ChildFilter(new ByRange<ItemChild>(nameof(ItemChild.Price), null, 20)),
                        new Sort<ItemChild>(nameof(ItemChild.Price), SortDirection.Desc),
                        new Sort<ItemChild>(nameof(ItemChild.Name)),
                        new Start(1),
                        new Limit(3),
                        new FL(new Fields<ItemChild>(nameof(ItemChild.Name), nameof(ItemChild.Price))))));

            Assert.That(queryBuilder.Render(new Builder(translations)), Is.EqualTo(
                @"?fl=name_s,id,parts:[subquery]&parts.q={!term f=_root_ v=$row.id}&parts.fq=+_nest_path_:""/parts"" +(child_price_d:[* TO ""20""])"
                + "&parts.fl=child_name_s,child_price_d&parts.rows=3&parts.start=1"
                + "&parts.sort=exists(child_price_d) desc,child_price_d desc,exists(child_name_s) asc,child_name_s asc,_docid_ asc&q=name_s:Bike&indent=false"));
        }

        [Test]
        public void Render_WithAChildPropertyAndNoSort_ReturnsThatPropertysChildrenWithTheChildTransformer()
        {
            var translations = new Dictionary<string, string>(_translations) { { "Parts", "parts" } };
            var queryBuilder = new QueryBuilder(new FL(new Child("Parts", new ChildFilter(new ByField<ItemChild>(nameof(ItemChild.Name), "it's")), new Limit(2))));

            Assert.That(queryBuilder.Render(new Builder(translations)), Is.EqualTo(
                @"?fl=*,[child childFilter=$solrcore.children.parts limit=2]&solrcore.children.parts=+_nest_path_:""/parts"" +(child_name_s:it's)&q=*:*&indent=false"));
        }

        [Test]
        public void Render_WithAChildPropertyAndAParentFieldList_KeepsTheSavedOrderWithASubquery()
        {
            var translations = new Dictionary<string, string>(_translations) { { "Parts", "parts" } };
            var queryBuilder = new QueryBuilder(new FL(new Fields("Name"), new Child("Parts")));

            Assert.That(queryBuilder.Render(new Builder(translations)), Is.EqualTo(
                @"?fl=name_s,id,parts:[subquery]&parts.q={!term f=_root_ v=$row.id}&parts.fq=_nest_path_:""/parts""&parts.fl=*&parts.rows=10000&parts.sort=_docid_ asc&q=*:*&indent=false"));
        }

        [Test]
        public void Render_WithAChildPropertyAndASolrFieldName_UsesTheNameAsItIs()
        {
            var queryBuilder = new QueryBuilder(new FL(new Child("parts", new Sort("price_d"))));

            Assert.That(queryBuilder.Render(new Builder(_translations)), Does.StartWith("?fl=*,id,parts:[subquery]&").And.Contains("&parts.rows=10000&parts.sort=exists(price_d) asc,price_d asc,_docid_ asc&"));
        }

        [Test]
        public void Child_WithAPropertyAndAPartItCantUse_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new Child("Parts", new ByField("Name", "Bell")));
        }

        [Test]
        public void Render_WithASpellCheck_SendsTheTextAndTheFieldsToCheckCorrectionsIn()
        {
            var queryBuilder = new QueryBuilder(
                new Q(new ByField("Name", "bkie")),
                new SpellCheck("bkie & helmt", new[] { "Name", "description_t" }, corrections: 12, suggestionsPerWord: 3));

            Assert.That(queryBuilder.Render(new Builder(_translations)), Is.EqualTo(
                "?q=name_s:bkie&indent=false&spellcheck=true&spellcheck.q=bkie \\& helmt&spellcheck.count=3&spellcheck.collate=true&spellcheck.collateExtendedResults=true"
                + "&spellcheck.maxCollations=12&spellcheck.maxCollationTries=12&spellcheck.collateParam.defType=edismax&spellcheck.collateParam.qf=name_s description_t&spellcheck.collateParam.mm=100%"));
        }

        [Test]
        public void Render_WithASpellCheckOfEmptyText_SendsNoSpellCheck()
        {
            var queryBuilder = new QueryBuilder(new SpellCheck(" ", new[] { "Name" }));

            Assert.That(queryBuilder.Render(new Builder(_translations)), Is.EqualTo("?q=*:*&indent=false"));
        }

        [TestCase("-bkie", @"\-bkie")]
        [TestCase("bkie name_s:Bike", @"bkie name_s\:Bike")]
        [TestCase("bkie AND helmt OR red NOT blue", @"bkie \AND helmt \OR red \NOT blue")]
        [TestCase("\"bkie helmt\"", "\\\"bkie helmt\\\"")]
        [TestCase("{!lucene}bkie", @"\{\!lucene\}bkie")]
        [TestCase("bkie \\", @"bkie \\")]
        [TestCase("bkie\thelmt  (red)", "bkie\thelmt  \\(red\\)")]
        [TestCase("ANDROID and bkie", "ANDROID and bkie")]
        public void Render_WithQuerySyntaxInTheSpellCheckText_EscapesEachWordAndKeepsTheSpaces(string text, string expected)
        {
            var queryBuilder = new QueryBuilder(new SpellCheck(text, new[] { "Name" }));

            Assert.That(queryBuilder.Render(new Builder(_translations)), Does.Contain($"&spellcheck.q={expected}&"));
        }

        [Test]
        public void SpellCheck_WithoutFields_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new SpellCheck("bkie", Array.Empty<string>()));
        }

        [Test]
        public void SpellCheck_WithAnEmptyOrNullFieldName_ThrowsArgumentException()
        {
            Assert.Multiple(() =>
            {
                Assert.Throws<ArgumentException>(() => new SpellCheck("bkie", new[] { "Name", string.Empty }));
                Assert.Throws<ArgumentException>(() => new SpellCheck("bkie", new[] { "Name", null! }));
            });
        }

        [Test]
        public void SpellCheck_WithNullText_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new SpellCheck(null!, new[] { "Name" }));
        }

        [TestCase(0, 5)]
        [TestCase(1, 0)]
        public void SpellCheck_WithACountThatIsNotPositive_ThrowsArgumentOutOfRangeException(int corrections, int suggestionsPerWord)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpellCheck("bkie", new[] { "Name" }, corrections, suggestionsPerWord));
        }

        [Test]
        public void Render_WhenCalled_ReturnsParentQueryString()
        {
            _builder = new Builder(_translations, _defaultQueries, true);

            var queryBuilder = new QueryBuilder(
                new Q(
                    new ParentWhich(
                        new ByField("Name", "Popsicles"),
                        new MinusNestPath(new NestPath("path", "to", "child")),
                        new PlusNestPath(new NestPath("different", "path", "to", "child"), new ByField("Price", "99.0"))
                    ))
            );

            var result = queryBuilder.Render(_builder);
            const string compare =
                "?q={!parent which=\"name_s:Popsicles -_nest_path_:\\\\/path\\\\/to\\\\/child\\\\/*\"}(+_nest_path_:\\/different\\/path\\/to\\/child +price_d:99.0)&indent=false";

            Assert.That(result, Is.EqualTo(compare));
        }

        [Test]
        public void Render_WhenCalled_ReturnsBasicParentQueryString()
        {
            _builder = new Builder(_translations, _defaultQueries, true);

            var queryBuilder = new QueryBuilder(
                new Q(
                    new ParentWhich(
                        minusNestPath: new MinusNestPath(new NestPath()),
                        plusNestPath: new PlusNestPath(new NestPath("path"), new ByField("Price", "98.0"))
                    ))
            );

            var result = queryBuilder.Render(_builder);
            const string compare =
                "?q={!parent which=\"*:* -_nest_path_:*\"}(+_nest_path_:\\/path +price_d:98.0)&indent=false";

            Assert.That(result, Is.EqualTo(compare));
        }

        [Test]
        public void Render_WhenCalled_ReturnsChildQueryString()
        {
            _builder = new Builder(_translations, _defaultQueries, true);

            var queryBuilder = new QueryBuilder(
                new Q(
                    new ChildOf(
                        new ByField("Name", "Popsicles"),
                        new MinusNestPath(new NestPath("path", "to", "child")),
                        new PlusNestPath(new NestPath("different", "path", "to", "child"), new ByField("Price", "1.01"))
                    ))
            );

            var result = queryBuilder.Render(_builder);
            const string compare =
                "?q={!child of=\"name_s:Popsicles -_nest_path_:\\\\/path\\\\/to\\\\/child\\\\/*\"}(+_nest_path_:\\/different\\/path\\/to\\/child +price_d:1.01)&indent=false";

            Assert.That(result, Is.EqualTo(compare));
        }

        [Test]
        public void Render_WhenTypeHasADefaultQuery_SendsItAsAFilterAndLeavesTheQueryAlone()
        {
            _builder = new Builder(_translations, _defaultQueries);

            var queryBuilder = new QueryBuilder(new Q(new SameOperatorQuery(new ByField("Name", "Bike"), new ByField("Name", "Car"))));

            Assert.That(queryBuilder.Render(_builder), Is.EqualTo("?fq=active_b:true&q=name_s:\"Bike\" name_s:\"Car\"&indent=false"));
        }

        [Test]
        public void Render_WhenChildOfHasParents_PutsTheParentsAfterTheFilterForAllParents()
        {
            var query = new ChildOf(parents: new ByField("Name", "Bike"));

            Assert.That(query.Render(new Builder(_translations)), Is.EqualTo("{!child of=\"*:* -_nest_path_:*\"}name_s:Bike"));
        }

        [Test]
        public void Render_WhenParentWhichHasNoParentFilter_UsesAllTopLevelDocuments()
        {
            var query = new ParentWhich(plusNestPath: new PlusNestPath(new NestPath("parts"), new ByField("Price", 5)));

            Assert.That(query.Render(new Builder(_translations)), Is.EqualTo("{!parent which=\"*:* -_nest_path_:*\"}(+_nest_path_:\\/parts +price_d:5)"));
        }

        [Test]
        public void Render_WhenANestPathIsReused_RendersTheSameEachTime()
        {
            var parts = new NestPath("parts");

            var first = new MinusNestPath(parts).Render(new Builder());
            var second = new MinusNestPath(parts).Render(new Builder());
            var asPlus = new PlusNestPath(parts).Render(new Builder());

            Assert.Multiple(() =>
            {
                Assert.That(second, Is.EqualTo(first));
                Assert.That(asPlus, Is.EqualTo("(+_nest_path_:\\/parts)"));
            });
        }

        [Test]
        public void Render_WhenAnOperatorQueryWasRenderedBefore_StillKeepsItsParentheses()
        {
            var nameIsAOrB = new ByField("Name", "a").Or(new ByField("Name", "b"));

            var renderedAlone = nameIsAOrB.Render(new Builder(_translations));
            var renderedInsideAQuery = new QueryBuilder(new Q(nameIsAOrB.And(new ByField("Type", 1)))).Render(new Builder(_translations));

            Assert.Multiple(() =>
            {
                Assert.That(renderedAlone, Is.EqualTo("name_s:a OR name_s:b"));
                Assert.That(renderedInsideAQuery, Does.Contain("q=((name_s:a OR name_s:b) AND type_i:1)"));
            });
        }

        [Test]
        public void Render_WhenAByFieldWasUsedInASameOperatorQuery_LeavesItUnquotedElsewhere()
        {
            var nameIsBike = new ByField("Name", "Bike");
            new QueryBuilder(new Q(new SameOperatorQuery(nameIsBike))).Render(new Builder(_translations));

            var renderedAlone = nameIsBike.Render(new Builder(_translations));

            Assert.That(renderedAlone, Is.EqualTo("name_s:Bike"));
        }

        [Test]
        public void Render_WithAJsonFacetOnPropertyNames_UsesTheSolrFieldNames()
        {
            _builder = new Builder(_translations);

            var queryBuilder = new QueryBuilder(new JsonFacet(
                new TermsFacet("names", "Name", TermsFacet.AllValues),
                new QueryFacet("active", new ByField("Active", true))));

            Assert.That(queryBuilder.Render(_builder), Is.EqualTo(ExpectedJsonFacetQuery));
        }

        [Test]
        public void JsonFacet_WhenTwoFacetsHaveTheSameName_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new JsonFacet(new TermsFacet("names", "Name"), new TermsFacet("names", "Type")));
        }

        [Test]
        public void Render_WithATaggedParentWhich_PutsTheTagInsideItsBlock()
        {
            _builder = new Builder(_translations);

            var queryBuilder = new QueryBuilder(new TaggedFQ("parts", new ParentWhich(plusNestPath: new PlusNestPath(new NestPath("parts"), new ByField("Name", "Bell")))));

            Assert.That(queryBuilder.Render(_builder), Is.EqualTo(ExpectedTaggedParentWhich));
        }
    }
}
