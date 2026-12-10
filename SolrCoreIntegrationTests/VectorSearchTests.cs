namespace SolrCoreIntegrationTests
{
    using System.Net;
    using System.Text;
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Repository;

    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class VectorSearchTests
    {
        private const string VectorField = "embedding_v3";
        private const string VectorFieldType = "{\"add-field-type\":{\"name\":\"knn_vector_3\",\"class\":\"solr.DenseVectorField\",\"vectorDimension\":3,\"similarityFunction\":\"cosine\"}}";
        private const string VectorFieldDefinition = "{\"add-field\":{\"name\":\"embedding_v3\",\"type\":\"knn_vector_3\",\"indexed\":true,\"stored\":true}}";

        private static readonly float[] RedVector = { 1f, 0f, 0f };

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private readonly bool _useJsonContext;

        public VectorSearchTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        private ISolrRepository<string, Product> Products => SolrServer.GetProducts(_useJsonContext);

        [OneTimeSetUp]
        public async Task AddVectorFieldAndProductsAsync()
        {
            await AddVectorFieldIfMissingAsync();
            var products = new[]
            {
                new Product { Tag = _tag, Name = "Red", Embedding = new[] { 1f, 0f, 0f } },
                new Product { Tag = _tag, Name = "Reddish", Embedding = new[] { 0.9f, 0.1f, 0f } },
                new Product { Tag = _tag, Name = "Blue", Embedding = new[] { 0f, 1f, 0f } },
                new Product { Tag = _tag, Name = "Green", Embedding = new[] { 0f, 0f, 1f } }
            };
            await Products.AddRangeAsync(products, SolrCommit.Hard);
        }

        [Test]
        public async Task SearchNearest_WhenCalled_ReturnsTheClosestVectorsFirst()
        {
            var products = await Tagged().SearchNearest(product => product.Embedding, RedVector, topK: 2).Take(2).ToListAsync();

            Assert.That(products.Select(product => product.Name), Is.EqualTo(new[] { "Red", "Reddish" }));
        }

        [Test]
        public async Task SearchNearest_WithAWhere_PicksTheNearestAmongTheFilteredProducts()
        {
            var products = await Tagged()
                .Where(product => product.Name == "Blue" || product.Name == "Green")
                .SearchNearest(product => product.Embedding, RedVector, topK: 2)
                .ToListAsync();

            Assert.That(products.Select(product => product.Name), Is.EquivalentTo(new[] { "Blue", "Green" }));
        }

        [Test]
        public async Task SearchNearest_WhenReadBack_KeepsTheStoredVector()
        {
            var reddish = await Tagged().Where(product => product.Name == "Reddish").FirstOrDefaultAsync();

            Assert.That(reddish?.Embedding, Is.EqualTo(new[] { 0.9f, 0.1f, 0f }));
        }

        [Test]
        public async Task SearchNearest_WithTheWrongNumberOfValues_ThrowsSolrExceptionWithSolrsMessage()
        {
            var exception = await Assert.ThrowsAsync<SolrException>(() => Tagged().SearchNearest(product => product.Embedding, new[] { 1f, 0f }).ToListAsync());

            Assert.That(exception?.Message, Does.Contain("dimension"));
        }

        [Test]
        public async Task SearchNearest_InEdgeCases_ReturnsTheNearestFirstWithTheirScores()
        {
            var scored = await Tagged().SearchNearest(product => product.Embedding, RedVector, topK: 2).ToScoredListAsync();
            var moreThanThere = await Tagged().SearchNearest(product => product.Embedding, RedVector, topK: 100).Take(100).ToListAsync();
            var noMatch = await Tagged().Where(product => product.Name == "No such product").SearchNearest(product => product.Embedding, RedVector).ToListAsync();
            var names = await Tagged().SearchNearest(product => product.Embedding, RedVector, topK: 2).Select(product => product.Name).ToListAsync();
            var paged = new List<string?>();
            await foreach (var product in Tagged().SearchNearest(product => product.Embedding, RedVector, topK: 2).AsAsyncEnumerable(pageSize: 1))
            {
                paged.Add(product.Name);
            }

            Assert.Multiple(() =>
            {
                Assert.That(scored.Select(result => result.Document.Name).Take(2), Is.EqualTo(new[] { "Red", "Reddish" }));
                Assert.That(scored.Select(result => result.Score), Is.Ordered.Descending);
                Assert.That(scored[0].Score, Is.EqualTo(1).Within(0.0001));
                Assert.That(moreThanThere.Select(product => product.Name), Is.EquivalentTo(new[] { "Red", "Reddish", "Blue", "Green" }));
                Assert.That(noMatch, Is.Empty);
                Assert.That(names.Take(2), Is.EqualTo(new[] { "Red", "Reddish" }));
                Assert.That(paged.Take(2), Is.EqualTo(new[] { "Red", "Reddish" }));
                Assert.That(paged, Is.Unique);
            });
        }

        private SolrQuery<string, Product> Tagged()
        {
            return Products.Where(product => product.Tag == _tag);
        }

        // Solr's default schema has no vector field type, so the tests add one the way an app's schema would.
        internal static async Task AddVectorFieldIfMissingAsync()
        {
            using var client = new HttpClient { BaseAddress = SolrServer.Address };
            var schemaPath = $"solr/{SolrServer.CoreName}/schema";
            using var existing = await client.GetAsync($"{schemaPath}/fields/{VectorField}");
            if (existing.StatusCode == HttpStatusCode.OK)
            {
                return;
            }

            foreach (var command in new[] { VectorFieldType, VectorFieldDefinition })
            {
                using var content = new StringContent(command, Encoding.UTF8, "application/json");
                using var response = await client.PostAsync($"{schemaPath}?updateTimeoutSecs=30", content);
                response.EnsureSuccessStatusCode();
            }
        }
    }
}
