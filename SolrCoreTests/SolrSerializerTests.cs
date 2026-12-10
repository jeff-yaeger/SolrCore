namespace SolrCoreTests
{
    using System.Text.Json.Serialization;
    using SolrCore.Autocompletion;
    using SolrCore.Facets;
    using SolrCore.Models;
    using SolrCore.Serializer;
    using SolrCore.SpellChecking;

    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class SolrSerializerTests
    {
        private const string SpellCheckResponse =
            @"{""response"":{""numFound"":0,""start"":0,""docs"":[]},""spellcheck"":{""suggestions"":[""bkie"",{""numFound"":2,""startOffset"":0,""endOffset"":4,""suggestion"":[""bike"",""blue""]}],"
            + @"""collations"":[""collation"",{""collationQuery"":""bike"",""hits"":2,""misspellingsAndCorrections"":[""bkie"",""bike""]}]}}";

        private const string ExtendedSpellCheckAsAMap =
            @"{""response"":{""numFound"":0,""start"":0,""docs"":[]},""spellcheck"":{""suggestions"":{""bkie"":{""numFound"":2,""startOffset"":0,""endOffset"":4,""origFreq"":0,""suggestion"":[{""word"":""bike"",""freq"":2},{""word"":""blue"",""freq"":1}]}},"
            + @"""correctlySpelled"":false,""collations"":{""collation"":{""collationQuery"":""bike"",""hits"":2,""misspellingsAndCorrections"":{""bkie"":""bike""}}}}}";

        private const string SpellCheckWrittenBack =
            @"{""suggestions"":[""bkie"",{""numFound"":2,""suggestion"":[""bike"",""blue""]}],""collations"":[""collation"",{""collationQuery"":""bike"",""hits"":2}]}";

        private const string EscapedCorrection =
            @"{""spellcheck"":{""suggestions"":[],""collations"":[""collation"",{""collationQuery"":""\\-bike name_s\\:Bell \\AND \\\\"",""hits"":1}]}}";

        private const string SpellCheckWithPartsLeftOut =
            @"{""spellcheck"":{""suggestions"":[""bkie"",{""numFound"":0}],""correctlySpelled"":false,""collations"":[""collation"",{""collationQuery"":""bike""}]}}";

        private const string FacetResponse =
            "{\"facets\":{\"count\":3,\"brand_s\":{\"buckets\":[{\"val\":\"Trek\",\"count\":2,\"color_s\":{\"buckets\":[{\"val\":\"Red\",\"count\":2}]}},{\"val\":5,\"count\":1}]},\"cheap\":{\"count\":1,\"brand_s\":{\"buckets\":[{\"val\":\"Trek\",\"count\":1}]}}}}";

        private const string FacetsWrittenBack =
            "{\"count\":3,\"brand_s\":{\"buckets\":[{\"val\":\"Trek\",\"count\":2,\"color_s\":{\"buckets\":[{\"val\":\"Red\",\"count\":2}]}},{\"val\":\"5\",\"count\":1}]},\"cheap\":{\"count\":1,\"brand_s\":{\"buckets\":[{\"val\":\"Trek\",\"count\":1}]}}}";

        private const string StatResponse =
            "{\"facets\":{\"count\":3,\"AveragePrice\":15.25,\"AveragePrice.valueCount\":2,\"firstDate\":\"2026-01-01T00:00:00Z\",\"MinimumPrice\":{\"count\":3,\"MinimumPrice\":1.5},\"brand_s\":{\"buckets\":[{\"val\":\"Trek\",\"count\":1,\"AveragePrice\":0.0,\"AveragePrice.valueCount\":0,\"total\":5}]}}}";

        private const string StatsWrittenBack =
            "{\"count\":3,\"brand_s\":{\"buckets\":[{\"val\":\"Trek\",\"count\":1,\"AveragePrice\":0.0,\"AveragePrice.valueCount\":0,\"total\":5}]},\"AveragePrice\":15.25,\"AveragePrice.valueCount\":2,\"firstDate\":\"2026-01-01T00:00:00Z\",\"MinimumPrice\":{\"count\":3,\"MinimumPrice\":1.5}}";

        private const string Serialized =
            "{\"type_i\":3,\"price_d\":2.1,\"id\":\"800eb4bc-b196-45f1-af36-78dcbb4cc388\",\"name_s\":\"name\",\"createdDate_dt\":\"2023-04-22T12:00:00Z\"}";

        private const string AtomicUpdateSerialized =
            "{\"name_s\":{\"set\":\"nameUpdate\"},\"description_s\":{\"remove\":2},\"active_b\":{\"inc\":-1},\"type_i\":{\"add-distinct\":2},\"price_d\":{\"add\":2.2},\"id\":\"800eb4bc-b196-45f1-af36-78dcbb4cc388\"}";

        private readonly bool _useJsonContext;
        private ItemUpdate _atomicUpdateItem = null!;
        private Item _item = null!;
        private ISolrSerializer _serializer = null!;

        public SolrSerializerTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        [SetUp]
        public void Setup()
        {
            _item = new Item
            {
                Id = "800eb4bc-b196-45f1-af36-78dcbb4cc388",
                Name = "name",
                Price = 2.1,
                Type = 3,
                CreatedDate = new DateTime(2023, 4, 22, 12, 0, 0, DateTimeKind.Utc)
            };

            _atomicUpdateItem = new ItemUpdate
            {
                Id = "800eb4bc-b196-45f1-af36-78dcbb4cc388",
                Active = new Increment(-1),
                Name = new Set("nameUpdate"),
                Price = new Add(2.2),
                Type = new AddDistinct(2),
                Description = new Remove(2)
            };

            _serializer = CreateSerializer();
        }

        [Test]
        public void Serialize_WhenCalled_ReturnsObjectSerialized()
        {
            var result = _serializer.Serialize(_item);
            Assert.That(result, Is.EqualTo(Serialized));
        }

        [Test]
        public void Deserialize_WhenCalled_ReturnsObjectDeserialized()
        {
            var result = _serializer.Deserialize<Item>(Serialized)!;

            Assert.Multiple(() =>
            {
                Assert.That(result.Id, Is.EqualTo("800eb4bc-b196-45f1-af36-78dcbb4cc388"));
                Assert.That(result.Name, Is.EqualTo("name"));
                Assert.That(result.Price, Is.EqualTo(2.1));
                Assert.That(result.Type, Is.EqualTo(3));
                Assert.That(result.CreatedDate, Is.EqualTo(new DateTime(2023, 4, 22, 12, 0, 0, DateTimeKind.Utc)));
            });
        }

        [Test]
        public void Serialize_WhenCalled_ReturnsAtomicUpdateObjectSerialized()
        {
            var result = _serializer.Serialize(_atomicUpdateItem);
            Assert.That(result, Is.EqualTo(AtomicUpdateSerialized));
        }

        [Test]
        public void Serialize_WhenDateIsAfternoon_WritesTwentyFourHourTime()
        {
            _item.CreatedDate = new DateTime(2023, 4, 22, 13, 5, 9, DateTimeKind.Utc);

            var result = _serializer.Serialize(_item);

            Assert.That(result, Does.Contain("\"createdDate_dt\":\"2023-04-22T13:05:09Z\""));
        }

        [Test]
        public void Serialize_WhenDateHasMilliseconds_KeepsMilliseconds()
        {
            _item.CreatedDate = new DateTime(2023, 4, 22, 12, 0, 0, 250, DateTimeKind.Utc);

            var result = _serializer.Serialize(_item);

            Assert.That(result, Does.Contain("\"createdDate_dt\":\"2023-04-22T12:00:00.25Z\""));
        }

        [Test]
        public void Serialize_WhenDateIsLocal_WritesUtc()
        {
            var utcDate = new DateTime(2023, 4, 22, 12, 0, 0, DateTimeKind.Utc);
            _item.CreatedDate = utcDate.ToLocalTime();

            var result = _serializer.Serialize(_item);

            Assert.That(result, Does.Contain("\"createdDate_dt\":\"2023-04-22T12:00:00Z\""));
        }

        [Test]
        public void Serialize_WhenUpdateIsInsideDictionary_ReturnsAtomicUpdate()
        {
            var softDelete = new Dictionary<string, object> { ["id"] = "1", ["active_b"] = new Set(false) };

            var result = _serializer.Serialize(softDelete);

            Assert.That(result, Is.EqualTo("{\"id\":\"1\",\"active_b\":{\"set\":false}}"));
        }

        [Test]
        public void Serialize_WhenValueHasQuotesAndAccents_WritesThemReadably()
        {
            _item.Name = "Café \"Deluxe\" & more";

            var result = _serializer.Serialize(_item);

            Assert.That(result, Does.Contain("\"name_s\":\"Café \\\"Deluxe\\\" & more\""));
        }

        [Test]
        public void Serialize_WhenSetValueIsNull_WritesSetNullSoSolrRemovesOnlyThatField()
        {
            var update = new ItemUpdate { Id = "1", Description = new Set(null) };

            var result = _serializer.Serialize(update);

            Assert.That(result, Is.EqualTo("{\"description_s\":{\"set\":null},\"id\":\"1\"}"));
        }

        [Test]
        public void Deserialize_WithSpellCheckResults_ReadsTheSuggestionsAndCorrectionsAndWritesThemBack()
        {
            var spellCheck = _serializer.Deserialize<SolrResponse<Item>>(SpellCheckResponse)!.SpellCheck;

            Assert.Multiple(() =>
            {
                Assert.That(spellCheck.Corrections, Is.EqualTo(new[] { new SpellingCorrection("bike", 2) }));
                Assert.That(spellCheck.Suggestions.Single().Word, Is.EqualTo("bkie"));
                Assert.That(spellCheck.Suggestions.Single().Alternatives, Is.EqualTo(new[] { "bike", "blue" }));
                Assert.That(_serializer.Serialize(spellCheck), Is.EqualTo(SpellCheckWrittenBack));
            });
        }

        [Test]
        public void Deserialize_WithExtendedSpellCheckResultsAsAMap_ReadsTheSameResults()
        {
            var spellCheck = _serializer.Deserialize<SolrResponse<Item>>(ExtendedSpellCheckAsAMap)!.SpellCheck;

            Assert.Multiple(() =>
            {
                Assert.That(spellCheck.Corrections, Is.EqualTo(new[] { new SpellingCorrection("bike", 2) }));
                Assert.That(spellCheck.Suggestions.Single().Word, Is.EqualTo("bkie"));
                Assert.That(spellCheck.Suggestions.Single().Alternatives, Is.EqualTo(new[] { "bike", "blue" }));
            });
        }

        [Test]
        public void Deserialize_WithAnEscapedCorrection_ReturnsTheTextTheUserTypedAndWritesItBackEscaped()
        {
            var spellCheck = _serializer.Deserialize<SolrResponse<Item>>(EscapedCorrection)!.SpellCheck;
            var writtenBack = _serializer.Serialize(spellCheck);

            Assert.Multiple(() =>
            {
                Assert.That(spellCheck.Corrections, Is.EqualTo(new[] { new SpellingCorrection("-bike name_s:Bell AND \\", 1) }));
                Assert.That(writtenBack, Does.Contain(@"""collationQuery"":""\\-bike name_s\\:Bell \\AND \\\\"""));
                Assert.That(_serializer.Deserialize<SpellCheckResults>(writtenBack)!.Corrections, Is.EqualTo(spellCheck.Corrections));
            });
        }

        [Test]
        public void Deserialize_WhenSpellCheckResultsLeaveOutParts_ReadsWhatIsThere()
        {
            var spellCheck = _serializer.Deserialize<SolrResponse<Item>>(SpellCheckWithPartsLeftOut)!.SpellCheck;
            var emptySection = _serializer.Deserialize<SolrResponse<Item>>(@"{""spellcheck"":{}}")!.SpellCheck;

            Assert.Multiple(() =>
            {
                Assert.That(spellCheck.Suggestions.Single().Word, Is.EqualTo("bkie"));
                Assert.That(spellCheck.Suggestions.Single().Alternatives, Is.Empty);
                Assert.That(spellCheck.Corrections, Is.EqualTo(new[] { new SpellingCorrection("bike", 0) }));
                Assert.That(emptySection.Suggestions, Is.Empty);
                Assert.That(emptySection.Corrections, Is.Empty);
            });
        }

        // Solr 9.11's output for json.nl=arrarr and json.nl=arrmap, which a handler's defaults can set.
        [TestCase(@"{""spellcheck"":{""suggestions"":[[""kettel"",{""numFound"":1,""startOffset"":10,""endOffset"":16,""suggestion"":[""kettle""]}]],""collations"":[[""collation"",{""collationQuery"":""marmalade kettle"",""hits"":2,""misspellingsAndCorrections"":[[""kettel"",""kettle""]]}]]}}")]
        [TestCase(@"{""spellcheck"":{""suggestions"":[{""kettel"":{""numFound"":1,""startOffset"":10,""endOffset"":16,""suggestion"":[""kettle""]}}],""collations"":[{""collation"":{""collationQuery"":""marmalade kettle"",""hits"":2,""misspellingsAndCorrections"":[{""kettel"":""kettle""}]}}]}}")]
        public void Deserialize_WithSpellCheckResultsInOtherListStyles_ReadsTheSameResults(string json)
        {
            var spellCheck = _serializer.Deserialize<SolrResponse<Item>>(json)!.SpellCheck;

            Assert.Multiple(() =>
            {
                Assert.That(spellCheck.Corrections, Is.EqualTo(new[] { new SpellingCorrection("marmalade kettle", 2) }));
                Assert.That(spellCheck.Suggestions.Single().Word, Is.EqualTo("kettel"));
                Assert.That(spellCheck.Suggestions.Single().Alternatives, Is.EqualTo(new[] { "kettle" }));
            });
        }

        [TestCase(@"{""facet_counts"":{""facet_fields"":{""solrcore_completions_start"":[""Bike Helmet"",2,""Bike Lock"",1],""solrcore_completions_words"":[""Red Bike"",1]}}}")]
        [TestCase(@"{""facet_counts"":{""facet_fields"":{""solrcore_completions_start"":{""Bike Helmet"":2,""Bike Lock"":1},""solrcore_completions_words"":{""Red Bike"":1}}}}")]
        [TestCase(@"{""facet_counts"":{""facet_fields"":{""solrcore_completions_start"":[[""Bike Helmet"",2],[""Bike Lock"",1]],""solrcore_completions_words"":[[""Red Bike"",1]]}}}")]
        [TestCase(@"{""facet_counts"":{""facet_fields"":{""solrcore_completions_start"":[{""Bike Helmet"":2},{""Bike Lock"":1}],""solrcore_completions_words"":[{""Red Bike"":1}]}}}")]
        [TestCase(@"{""facet_counts"":{""facet_fields"":{""solrcore_completions_start"":[""Bike Helmet"",2,""Bike Lock"",1,null,7],""solrcore_completions_words"":[""Red Bike"",1,null,7]}}}")]
        public void Deserialize_WithCompletionsInEachListStyle_ReadsTheSameCompletions(string json)
        {
            var completions = _serializer.Deserialize<SolrResponse<Item>>(json)!.Completions;

            Assert.That(completions, Is.EqualTo(new[] { new Completion("Bike Helmet", 2), new Completion("Bike Lock", 1), new Completion("Red Bike", 1) }));
        }

        [TestCase(@"{""facet_counts"":{}}")]
        [TestCase(@"{""facet_counts"":{""facet_fields"":{""solrcore_completions_start"":[]}}}")]
        [TestCase(@"{""facet_counts"":{""facet_fields"":{""solrcore_completions_start"":""unexpected""}}}")]
        [TestCase(@"{""facet_counts"":{""facet_fields"":[]}}")]
        public void Deserialize_WithCompletionsMissingOrEmpty_ReadsNone(string json)
        {
            var completions = _serializer.Deserialize<SolrResponse<Item>>(json)!.Completions;

            Assert.That(completions, Is.Empty);
        }

        [Test]
        public void SerializeAndDeserialize_WhenTheDocumentIsARecord_UseItsConstructor()
        {
            var json = "{\"response\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"1\",\"name_s\":\"Bike\"}]}}";

            var record = _serializer.Deserialize<SolrResponse<RecordSample>>(json)!.Response.Docs.Single();

            Assert.Multiple(() =>
            {
                Assert.That(record, Is.EqualTo(new RecordSample("1", "Bike")));
                Assert.That(_serializer.Serialize(record), Is.EqualTo("{\"id\":\"1\",\"name_s\":\"Bike\"}"));
            });
        }

        [Test]
        public void Deserialize_WithoutSpellCheck_ReturnsEmptyResults()
        {
            var spellCheck = _serializer.Deserialize<SolrResponse<Item>>(FacetResponse)!.SpellCheck;

            Assert.Multiple(() =>
            {
                Assert.That(spellCheck.Suggestions, Is.Empty);
                Assert.That(spellCheck.Corrections, Is.Empty);
            });
        }

        [Test]
        public void Serialize_WhenAResponseHasFacets_WritesThemBack()
        {
            var response = _serializer.Deserialize<SolrResponse<Item>>(FacetResponse);

            Assert.That(_serializer.Serialize(response!.Facets), Is.EqualTo(FacetsWrittenBack));
        }

        [Test]
        public void Deserialize_WhenAQueryFacetHasFacetsInside_ReadsThemWithGetFacets()
        {
            var response = _serializer.Deserialize<SolrResponse<Item>>(FacetResponse);

            var cheap = response!.Facets.GetFacets("cheap");
            Assert.Multiple(() =>
            {
                Assert.That(response.Facets.GetCount("cheap"), Is.EqualTo(1));
                Assert.That(cheap.Count, Is.EqualTo(1));
                Assert.That(cheap.GetBuckets("brand_s"), Is.EqualTo(new[] { new FacetBucket("Trek", 1) }));
                Assert.That(response.Facets.GetFacets("missing").Count, Is.Zero);
                Assert.That(response.Facets.GetBuckets("brand_s")[1].Facets.GetBuckets("color_s"), Is.Empty);
            });
        }

        [Test]
        public void Deserialize_WhenTheFacetsHaveStats_ReadsThemAndWritesThemBack()
        {
            var facets = _serializer.Deserialize<SolrResponse<Item>>(StatResponse)!.Facets;

            var trek = facets.GetBuckets("brand_s").Single();
            Assert.Multiple(() =>
            {
                Assert.That(facets.GetStat("AveragePrice"), Is.EqualTo(15.25));
                Assert.That(facets.GetStatText("AveragePrice"), Is.EqualTo("15.25"));
                Assert.That(facets.GetStat("MinimumPrice"), Is.EqualTo(1.5));
                Assert.That(facets.GetStatText("firstDate"), Is.EqualTo("2026-01-01T00:00:00Z"));
                Assert.That(facets.GetStat("firstDate"), Is.Null);
                Assert.That(facets.GetStat("missing"), Is.Null);
                Assert.That(trek.Facets.GetStat("AveragePrice"), Is.Null);
                Assert.That(trek.Facets.GetStat("total"), Is.EqualTo(5));
                Assert.That(trek.Value, Is.EqualTo("Trek"));
                Assert.That(_serializer.Serialize(facets), Is.EqualTo(StatsWrittenBack));
                Assert.That(_serializer.Deserialize<FacetResults>(StatsWrittenBack), Is.EqualTo(facets));
            });
        }

        [Test]
        public void Deserialize_WhenReadTwice_GivesEqualFacetsThatPrintReadably()
        {
            var first = _serializer.Deserialize<SolrResponse<Item>>(FacetResponse)!.Facets;
            var second = _serializer.Deserialize<SolrResponse<Item>>(FacetResponse)!.Facets;

            var trek = first.GetBuckets("brand_s")[0];
            Assert.Multiple(() =>
            {
                Assert.That(first, Is.EqualTo(second));
                Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
                Assert.That(trek, Is.EqualTo(second.GetBuckets("brand_s")[0]));
                Assert.That(trek, Is.Not.EqualTo(new FacetBucket("Trek", 2)));
                Assert.That(first.GetBuckets("brand_s")[1], Is.EqualTo(new FacetBucket("5", 1)));
                Assert.That(first, Is.Not.EqualTo(first.GetFacets("cheap")));
                Assert.That(trek.ToString(), Is.EqualTo("FacetBucket { Value = Trek, Count = 2, Facets = { Count = 2, Facets = [color_s] } }"));
            });
        }

        [Test]
        public void Deserialize_WhenSolrGivesADateOnlyBackAsMidnight_ReadsTheDate()
        {
            var result = _serializer.Deserialize<DateSample>("{\"day\":\"2026-06-15T00:00:00Z\",\"days\":[\"2026-06-15\",\"2025-01-31T00:00:00Z\"]}");

            Assert.Multiple(() =>
            {
                Assert.That(result?.Day, Is.EqualTo(new DateOnly(2026, 6, 15)));
                Assert.That(result?.Days, Is.EqualTo(new[] { new DateOnly(2026, 6, 15), new DateOnly(2025, 1, 31) }));
            });
        }

        [Test]
        public void Serialize_WhenValueIsADateOnly_WritesTheDate()
        {
            var result = _serializer.Serialize(new DateSample { Day = new DateOnly(2026, 6, 15) });

            Assert.That(result, Is.EqualTo("{\"day\":\"2026-06-15\"}"));
        }

        [Test]
        public void SerializeAndDeserialize_WhenNumberIsNaNOrInfinity_UseTheStringsSolrUses()
        {
            var written = _serializer.Serialize(new NumberSample { Value = double.NaN, Values = new[] { double.PositiveInfinity, double.NegativeInfinity, 1.5 } });
            var read = _serializer.Deserialize<NumberSample>("{\"value\":\"NaN\",\"values\":[\"Infinity\",\"-Infinity\",1.5]}");

            Assert.Multiple(() =>
            {
                Assert.That(written, Is.EqualTo("{\"value\":\"NaN\",\"values\":[\"Infinity\",\"-Infinity\",1.5]}"));
                Assert.That(read?.Value, Is.NaN);
                Assert.That(read?.Values, Is.EqualTo(new[] { double.PositiveInfinity, double.NegativeInfinity, 1.5 }));
            });
        }

        [Test]
        public void Deserialize_WhenSolrSendsOneChildAsAnObject_ReadsAListWithOneItem()
        {
            var result = _serializer.Deserialize<ParentSample>(
                "{\"list\":{\"id\":\"a\"},\"array\":{\"id\":\"b\"},\"readOnly\":{\"id\":\"c\"},\"sequence\":{\"id\":\"d\"},\"collection\":{\"id\":\"e\"}}");

            Assert.Multiple(() =>
            {
                Assert.That(result?.List?.Select(child => child.Id), Is.EqualTo(new[] { "a" }));
                Assert.That(result?.Array?.Select(child => child.Id), Is.EqualTo(new[] { "b" }));
                Assert.That(result?.ReadOnly?.Select(child => child.Id), Is.EqualTo(new[] { "c" }));
                Assert.That(result?.Sequence?.Select(child => child.Id), Is.EqualTo(new[] { "d" }));
                Assert.That(result?.Collection?.Select(child => child.Id), Is.EqualTo(new[] { "e" }));
            });
        }

        [Test]
        public void SerializeAndDeserialize_WhenChildrenAreAList_KeepTheList()
        {
            var json = "{\"list\":[{\"id\":\"a\"},{\"id\":\"b\"}],\"array\":[],\"names\":[\"x\"]}";

            var result = _serializer.Deserialize<ParentSample>(json);

            Assert.Multiple(() =>
            {
                Assert.That(result?.List?.Select(child => child.Id), Is.EqualTo(new[] { "a", "b" }));
                Assert.That(result?.Array, Is.Empty);
                Assert.That(result?.ReadOnly, Is.Null);
                Assert.That(_serializer.Serialize(result), Is.EqualTo(json));
            });
        }

        [Test]
        public void Deserialize_WhenChildrenComeFromASubquery_ReadsTheDocuments()
        {
            var json = "{\"list\":{\"numFound\":3,\"start\":1,\"numFoundExact\":true,\"docs\":[{\"id\":\"b\"},{\"id\":\"c\"}]},"
                + "\"array\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"d\"}]},"
                + "\"readOnly\":{\"numFound\":0,\"start\":0,\"docs\":[]}}";

            var result = _serializer.Deserialize<ParentSample>(json);

            Assert.Multiple(() =>
            {
                Assert.That(result?.List?.Select(child => child.Id), Is.EqualTo(new[] { "b", "c" }));
                Assert.That(result?.Array?.Select(child => child.Id), Is.EqualTo(new[] { "d" }));
                Assert.That(result?.ReadOnly, Is.Null);
            });
        }

        private ISolrSerializer CreateSerializer()
        {
#if NET9_0_OR_GREATER
            return _useJsonContext ? new SolrSerializer(TestJsonContext.Default) : new SolrSerializer();
#else
            return new SolrSerializer();
#endif
        }

        public class ParentSample
        {
            [SolrFieldName("list")]
            public List<ChildSample>? List { get; set; }

            [SolrFieldName("array")]
            public ChildSample[]? Array { get; set; }

            [SolrFieldName("readOnly")]
            public IReadOnlyList<ChildSample>? ReadOnly { get; set; }

            [SolrFieldName("names")]
            public List<string>? Names { get; set; }

            [SolrFieldName("sequence")]
            public IEnumerable<ChildSample>? Sequence { get; set; }

            [SolrFieldName("collection")]
            public System.Collections.ObjectModel.Collection<ChildSample>? Collection { get; set; }
        }

        public class ChildSample
        {
            [SolrFieldName("id")]
            public string? Id { get; set; }
        }

        public record RecordSample([property: SolrFieldName("id")] string Id, [property: SolrFieldName("name_s")] string? Name);

        public class DateSample
        {
            [SolrFieldName("day")]
            public DateOnly? Day { get; set; }

            [SolrFieldName("days")]
            public DateOnly[]? Days { get; set; }
        }

        public class NumberSample
        {
            [SolrFieldName("value")]
            public double Value { get; set; }

            [SolrFieldName("values")]
            public double[]? Values { get; set; }
        }
    }

    public class Item
    {
        [SolrFieldName("type_i")]
        public int? Type { get; set; }

        [SolrFieldName("price_d")]
        public double? Price { get; set; }

        [SolrFieldName("id")]
        public string? Id { get; set; }

        [SolrFieldName("name_s")]
        public string? Name { get; set; }

        [SolrFieldName("createdDate_dt")]
        public DateTime CreatedDate { get; set; }
    }

    public class ItemUpdate
    {
        [SolrFieldName("name_s")]
        public IUpdate? Name { get; set; }

        [SolrFieldName("description_s")]
        public IUpdate? Description { get; set; }

        [SolrFieldName("active_b")]
        public IUpdate? Active { get; set; }

        [SolrFieldName("type_i")]
        public IUpdate? Type { get; set; }

        [SolrFieldName("price_d")]
        public IUpdate? Price { get; set; }

        [SolrFieldName("shouldBeIgnored_txt")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public IUpdate? ShouldBeIgnored { get; set; }

        [SolrFieldName("id")]
        public string? Id { get; set; }
    }
}
