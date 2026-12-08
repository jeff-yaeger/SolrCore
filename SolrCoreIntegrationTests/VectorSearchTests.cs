namespace SolrCoreIntegrationTests
{
    using System.Net;
    using System.Text;
    using Models;
    using SolrCore;
    using SolrCore.Linq;

    public class VectorSearchTests
    {
        private const string VectorField = "embedding_v3";
        private const string VectorFieldType = "{\"add-field-type\":{\"name\":\"knn_vector_3\",\"class\":\"solr.DenseVectorField\",\"vectorDimension\":3,\"similarityFunction\":\"cosine\"}}";
        private const string VectorFieldDefinition = "{\"add-field\":{\"name\":\"embedding_v3\",\"type\":\"knn_vector_3\",\"indexed\":true,\"stored\":true}}";

        private static readonly float[] RedVector = { 1f, 0f, 0f };

        private readonly string _tag = Guid.NewGuid().ToString("N");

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
            await SolrServer.Products.AddRangeAsync(products, SolrCommit.Hard);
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

        private SolrQuery<string, Product> Tagged()
        {
            return SolrServer.Products.Where(product => product.Tag == _tag);
        }

        // Solr's default schema has no vector field type, so the tests add one the way an app's schema would.
        private static async Task AddVectorFieldIfMissingAsync()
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
