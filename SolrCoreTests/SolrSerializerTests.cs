namespace SolrCoreTests
{
    using System.Text.Json.Serialization;
    using SolrCore.Models;
    using SolrCore.Serializer;

    public class SolrSerializerTests
    {
        private const string FacetResponse =
            "{\"facets\":{\"count\":3,\"brand_s\":{\"buckets\":[{\"val\":\"Trek\",\"count\":2,\"color_s\":{\"buckets\":[{\"val\":\"Red\",\"count\":2}]}},{\"val\":5,\"count\":1}]},\"cheap\":{\"count\":1}}}";

        private const string FacetsWrittenBack =
            "{\"count\":3,\"brand_s\":{\"buckets\":[{\"val\":\"Trek\",\"count\":2,\"color_s\":{\"buckets\":[{\"val\":\"Red\",\"count\":2}]}},{\"val\":\"5\",\"count\":1}]},\"cheap\":{\"count\":1}}";

        private const string Serialized =
            "{\"type_i\":3,\"price_d\":2.1,\"id\":\"800eb4bc-b196-45f1-af36-78dcbb4cc388\",\"name_s\":\"name\",\"createdDate_dt\":\"2023-04-22T12:00:00Z\"}";

        private const string AtomicUpdateSerialized =
            "{\"name_s\":{\"set\":\"nameUpdate\"},\"description_s\":{\"remove\":2},\"active_b\":{\"inc\":-1},\"type_i\":{\"add-distinct\":2},\"price_d\":{\"add\":2.2},\"id\":\"800eb4bc-b196-45f1-af36-78dcbb4cc388\"}";

        private ItemUpdate _atomicUpdateItem = null!;
        private Item _item = null!;
        private ISolrSerializer _serializer = null!;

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

            _serializer = new SolrSerializer();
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
        public void Serialize_WhenAResponseHasFacets_WritesThemBack()
        {
            var response = _serializer.Deserialize<SolrResponse<Item>>(FacetResponse);

            Assert.That(_serializer.Serialize(response!.Facets), Is.EqualTo(FacetsWrittenBack));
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
