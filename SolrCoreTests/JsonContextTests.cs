#if NET9_0_OR_GREATER
namespace SolrCoreTests
{
    using System.Net;
    using System.Text.Json.Serialization;
    using System.Text.Json.Serialization.Metadata;
    using Fakes;
    using Microsoft.Extensions.DependencyInjection;
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Models;
    using SolrCore.Repository;
    using SolrCore.Serializer;

    public partial class JsonContextTests
    {
        private const string TwoItems = "[{\"id\":\"1\",\"name_s\":\"Bike\",\"createdDate_dt\":\"2026-01-01T00:00:00Z\"},{\"id\":\"2\",\"name_s\":\"Bell\",\"createdDate_dt\":\"2026-01-01T00:00:00Z\"}]";
        private const string NoDocuments = "{\"response\":{\"numFound\":0,\"start\":0,\"docs\":[]}}";
        private const string OneItem = "{\"response\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"1\",\"name_s\":\"Bike\"}]}}";
        private const string OneStatus = "{\"response\":{\"numFound\":1,\"start\":0,\"docs\":[{\"id\":\"1\",\"status_s\":2,\"Notes\":\"plain name\"}]}}";

        private IReadOnlyCollection<Item> _items = null!;
        private SolrSerializer _serializer = null!;

        [SetUp]
        public void Setup()
        {
            var created = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            _items = new List<Item>
            {
                new Item { Id = "1", Name = "Bike", CreatedDate = created },
                new Item { Id = "2", Name = "Bell", CreatedDate = created }
            };
            _serializer = new SolrSerializer(TestJsonContext.Default);
        }

        [Test]
        public void Serialize_WhenTheCollectionTypeIsNotInTheContext_WritesEachDocument()
        {
            Assert.Multiple(() =>
            {
                Assert.That(_serializer.Serialize(_items), Is.EqualTo(TwoItems));
                Assert.That(_serializer.Serialize(_items.ToArray()), Is.EqualTo(TwoItems));
                Assert.That(new SolrSerializer().Serialize(_items), Is.EqualTo(TwoItems));
            });
        }

        [Test]
        public void Deserialize_WhenTheTypeIsNotInTheContext_SaysWhichTypeToAdd()
        {
            var exception = Assert.Throws<NotSupportedException>(() => _serializer.Deserialize<SolrResponse<SolrSerializerTests.ChildSample>>("{}"));

            Assert.That(exception?.Message, Does.Contain("[JsonSerializable(typeof(SolrResponse<ChildSample>))]"));
        }

        [Test]
        public void Serialize_WhenAnUpdateHoldsATypeThatIsNotInAnyContext_ThrowsNamingTheType()
        {
            var update = new ItemUpdate { Id = "1", Name = new Set(new UnlistedValue()) };

            var exception = Assert.Throws<NotSupportedException>(() => _serializer.Serialize(update));

            Assert.That(exception?.Message, Does.Contain(nameof(UnlistedValue)));
        }

        [TestCaseSource(nameof(BuiltInValues))]
        public void Serialize_WhenAnUpdateHoldsABuiltInType_WritesItWithoutTheAppListingIt(object value)
        {
            var update = new ItemUpdate { Id = "1", Name = new Set(value), Description = new AddDistinct(value), Active = new Remove(value) };

            Assert.That(_serializer.Serialize(update), Is.EqualTo(new SolrSerializer().Serialize(update)));
        }

        [Test]
        public async Task Where_WhenTheContextSavesEnumsByName_SearchesForTheName()
        {
            using var handler = new RecordingHttpMessageHandler { ResponseContent = NoDocuments };
            await using var provider = CreateServices(handler, StringEnumContext.Default);
            var statuses = provider.GetRequiredService<ISolrRepository<string, StatusSample>>();

            await statuses.AddAsync(new StatusSample { Id = "1", Status = CatalogStatus.Sold, MaybeStatus = CatalogStatus.Draft, Statuses = new List<CatalogStatus> { CatalogStatus.Draft } });
            await statuses.Where(sample => sample.Status == CatalogStatus.Sold && sample.MaybeStatus == CatalogStatus.Draft && sample.Statuses!.Contains(CatalogStatus.Sold)).ToListAsync();

            var search = WebUtility.UrlDecode(handler.Requests[1].Content);
            Assert.Multiple(() =>
            {
                Assert.That(handler.Requests[0].Content, Does.Contain("\"status_s\":\"Sold\",\"maybeStatus_s\":\"Draft\",\"statuses_ss\":[\"Draft\"]"));
                Assert.That(search, Does.Contain("status_s:Sold").And.Contain("maybeStatus_s:Draft").And.Contain("statuses_ss:Sold"));
            });
        }

        [Test]
        public async Task Where_WhenTheContextSavesEnumsByNameAndTheSearchComparesSizes_Throws()
        {
            using var handler = new RecordingHttpMessageHandler { ResponseContent = NoDocuments };
            await using var provider = CreateServices(handler, StringEnumContext.Default);
            var statuses = provider.GetRequiredService<ISolrRepository<string, StatusSample>>();

            Assert.Throws<NotSupportedException>(() => statuses.Where(sample => sample.Status > CatalogStatus.Draft));
        }

        // SolrCore reads and writes with its own options, so converters listed in the context's options aren't used either.
        [TestCaseSource(nameof(NumberEnumContexts))]
        public async Task Where_WhenTheContextSavesEnumsAsNumbers_SearchesForTheNumber(IJsonTypeInfoResolver context)
        {
            using var handler = new RecordingHttpMessageHandler { ResponseContent = NoDocuments };
            await using var provider = CreateServices(handler, context);
            var statuses = provider.GetRequiredService<ISolrRepository<string, StatusSample>>();

            await statuses.AddAsync(new StatusSample { Id = "1", Status = CatalogStatus.Sold });
            await statuses.Where(sample => sample.Status == CatalogStatus.Sold && sample.Status > CatalogStatus.Draft).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(handler.Requests[0].Content, Does.Contain("\"status_s\":2"));
                Assert.That(WebUtility.UrlDecode(handler.Requests[1].Content), Does.Contain("status_s:2").And.Contain("status_s:{\"1\" TO *]"));
            });
        }

        [Test]
        public void SerializeAndDeserialize_WhenTheContextHasItsOwnNamingAndNullOptions_WorkTheWayReflectionDoes()
        {
            var sample = new StatusSample { Id = "1", Status = CatalogStatus.Sold, Notes = "plain name", Count = 3 };
            var serializer = new SolrSerializer(OtherOptionsContext.Default);

            Assert.Multiple(() =>
            {
                Assert.That(serializer.Serialize(sample), Is.EqualTo("{\"id\":\"1\",\"status_s\":2,\"count_i\":3,\"Notes\":\"plain name\"}"));
                Assert.That(serializer.Serialize(sample), Is.EqualTo(new SolrSerializer().Serialize(sample)));
                Assert.That(serializer.Deserialize<SolrResponse<StatusSample>>(OneStatus)!.Response.Docs.Single().Notes, Is.EqualTo("plain name"));
            });
        }

        [Test]
        public void Serialize_WhenTheContextIsSerializationOnly_ThrowsBecauseSolrCoreNeedsTheMetadata()
        {
            var serializer = new SolrSerializer(SerializationOnlyContext.Default);

            Assert.Throws<InvalidOperationException>(() => serializer.Serialize(new StatusSample { Id = "1" }));
        }

        [Test]
        public void Deserialize_WithTwoContextsCombined_ReadsTypesFromBoth()
        {
            var serializer = new SolrSerializer(JsonTypeInfoResolver.Combine(TestJsonContext.Default, NumberEnumContext.Default));

            Assert.Multiple(() =>
            {
                Assert.That(serializer.Deserialize<SolrResponse<Item>>(OneItem)!.Response.Docs.Single().Name, Is.EqualTo("Bike"));
                Assert.That(serializer.Deserialize<SolrResponse<StatusSample>>(OneStatus)!.Response.Docs.Single().Status, Is.EqualTo(CatalogStatus.Sold));
            });
        }

        [Test]
        public async Task ToScoredListAsync_WhenTheContextLeavesOutTheScoredResponse_SaysWhichTypeToAdd()
        {
            using var handler = new RecordingHttpMessageHandler { ResponseContent = NoDocuments };
            await using var provider = CreateServices(handler, NumberEnumContext.Default);
            var statuses = provider.GetRequiredService<ISolrRepository<string, StatusSample>>();

            var exception = await Assert.ThrowsAsync<NotSupportedException>(() => statuses.Where(sample => sample.Id == "1").ToScoredListAsync());

            Assert.That(exception?.Message, Does.Contain("[JsonSerializable(typeof(SolrResponse<ScoredDocument<StatusSample>>))]"));
        }

        [Test]
        public void UseSerializer_AfterUseJsonContext_ReplacesTheContext()
        {
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/")).UseJsonContext(TestJsonContext.Default).UseSerializer<OwnSerializer>();

            using var provider = services.BuildServiceProvider();

            Assert.That(provider.GetRequiredService<ISolrSerializer>(), Is.InstanceOf<OwnSerializer>());
        }

        [Test]
        public void UseJsonContext_AfterUseSerializer_ReplacesTheSerializer()
        {
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/")).UseSerializer<OwnSerializer>().UseJsonContext(TestJsonContext.Default);

            using var provider = services.BuildServiceProvider();

            Assert.That(provider.GetRequiredService<ISolrSerializer>(), Is.InstanceOf<SolrSerializer>());
        }

        [Test]
        public async Task UseJsonContext_WhenAnotherServerIsAddedLater_ReadsItsDocumentsThroughTheContextToo()
        {
            using var handler = new RecordingHttpMessageHandler { ResponseContent = NoDocuments };
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/")).UseJsonContext(TestJsonContext.Default);
            services.AddSolrCore("reporting", options => options.BaseAddress = new Uri("http://reports:8983/"))
                .AddSolrRepository<string, StatusSample>("statuses")
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => handler);
            await using var provider = services.BuildServiceProvider();
            var statuses = provider.GetRequiredService<ISolrRepository<string, StatusSample>>();

            var exception = await Assert.ThrowsAsync<NotSupportedException>(() => statuses.Where(sample => sample.Id == "1").ToListAsync());

            Assert.That(exception?.Message, Does.Contain("SolrResponse<StatusSample>"));
        }

        [Test]
        public void UseJsonContext_WhenTheContextIsNull_Throws()
        {
            var solr = new ServiceCollection().AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/"));

            Assert.Throws<ArgumentNullException>(() => solr.UseJsonContext(null!));
        }

        private static ServiceProvider CreateServices(RecordingHttpMessageHandler handler, IJsonTypeInfoResolver context)
        {
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/"))
                .AddSolrRepository<string, StatusSample>("statuses")
                .UseJsonContext(context)
                .HttpClient.ConfigurePrimaryHttpMessageHandler(() => handler);
            return services.BuildServiceProvider();
        }

        private static IEnumerable<TestCaseData> NumberEnumContexts()
        {
            yield return new TestCaseData(NumberEnumContext.Default).SetArgDisplayNames("no enum options");
            yield return new TestCaseData(EnumConverterContext.Default).SetArgDisplayNames("a converter in the options");
        }

        private static IEnumerable<TestCaseData> BuiltInValues()
        {
            var date = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            var offset = new DateTimeOffset(date);
            var day = new DateOnly(2026, 1, 2);
            var id = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");
            var values = new object[]
            {
                "text", 5, 5L, 2.5, 2.5f, 2.5m, true, date, offset, day, id,
                new[] { "a", "b" }, new[] { 1, 2 }, new[] { 1L, 2L }, new[] { 1.5, 2.5 }, new[] { 1.5f }, new[] { 1.5m }, new[] { true, false },
                new[] { date }, new[] { offset }, new[] { day }, new[] { id },
                new List<string> { "a" }, new List<int> { 1 }, new List<long> { 1L }, new List<double> { 1.5 }, new List<float> { 1.5f }, new List<decimal> { 1.5m },
                new List<bool> { true }, new List<DateTime> { date }, new List<DateTimeOffset> { offset }, new List<DateOnly> { day }, new List<Guid> { id }
            };
            return values.Select(value => new TestCaseData(value).SetArgDisplayNames(DescribeType(value.GetType())));
        }

        private static string DescribeType(Type type)
        {
            return type.IsGenericType ? $"List<{type.GetGenericArguments()[0].Name}>" : type.Name;
        }

        [JsonSourceGenerationOptions(UseStringEnumConverter = true)]
        [JsonSerializable(typeof(SolrResponse<StatusSample>))]
        private partial class StringEnumContext : JsonSerializerContext
        {
        }

        [JsonSourceGenerationOptions(Converters = new[] { typeof(JsonStringEnumConverter<CatalogStatus>) })]
        [JsonSerializable(typeof(SolrResponse<StatusSample>))]
        private partial class EnumConverterContext : JsonSerializerContext
        {
        }

        [JsonSerializable(typeof(SolrResponse<StatusSample>))]
        private partial class NumberEnumContext : JsonSerializerContext
        {
        }

        [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.Never, NumberHandling = JsonNumberHandling.WriteAsString)]
        [JsonSerializable(typeof(SolrResponse<StatusSample>))]
        private partial class OtherOptionsContext : JsonSerializerContext
        {
        }

        [JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Serialization)]
        [JsonSerializable(typeof(StatusSample))]
        private partial class SerializationOnlyContext : JsonSerializerContext
        {
        }

        private sealed class UnlistedValue
        {
        }

        private sealed class OwnSerializer : ISolrSerializer
        {
            public string Serialize<TValue>(TValue value)
            {
                throw new NotSupportedException();
            }

            public TValue? Deserialize<TValue>(string json)
            {
                throw new NotSupportedException();
            }
        }
    }
}
#endif
