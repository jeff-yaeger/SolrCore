#if NET9_0_OR_GREATER
namespace SolrCoreTests
{
    using Microsoft.Extensions.DependencyInjection;
    using SolrCore;
    using SolrCore.Models;
    using SolrCore.Serializer;

    public class JsonContextTests
    {
        private const string TwoItems = "[{\"id\":\"1\",\"name_s\":\"Bike\",\"createdDate_dt\":\"2026-01-01T00:00:00Z\"},{\"id\":\"2\",\"name_s\":\"Bell\",\"createdDate_dt\":\"2026-01-01T00:00:00Z\"}]";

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

        [Test]
        public void UseJsonContext_WhenTheContextIsNull_Throws()
        {
            var solr = new ServiceCollection().AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/"));

            Assert.Throws<ArgumentNullException>(() => solr.UseJsonContext(null!));
        }

        private sealed class UnlistedValue
        {
        }
    }
}
#endif
