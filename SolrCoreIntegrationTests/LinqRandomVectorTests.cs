namespace SolrCoreIntegrationTests
{
    using System.Linq.Expressions;
    using Models;
    using SolrCore;
    using SolrCore.Linq;

    // Searches random vectors under random conditions, and compares with the products C# finds closest by cosine similarity.
    // Solr's vector index is approximate and can miss a close product, so each search may miss one and all of them together must find almost all.
    public class LinqRandomVectorTests
    {
        private const int CaseCount = 60;
        private const int ProductCount = 60;

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private List<Product> _products = new();
        private int _found;
        private int _expected;

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            await VectorSearchTests.AddVectorFieldIfMissingAsync();
            var random = new Random(20261213);
            _products = Enumerable.Range(0, ProductCount).Select(index =>
            {
                var product = LinqRandomConditionTests.CreateProduct(random);
                product.Tag = _tag;
                product.Embedding = index % 10 == 0 ? null : RandomVector(random);
                return product;
            }).ToList();
            await SolrServer.Products.AddRangeAsync(_products, SolrCommit.Hard);
        }

        [TestCaseSource(nameof(Cases))]
        public async Task SearchNearest_WithARandomVectorAndCondition_ReturnsTheClosestProductsFirst(Expression<Func<Product, bool>> predicate, float[] vector, int topK)
        {
            var expected = _products.Where(predicate.Compile())
                .Where(product => product.Embedding != null)
                .OrderByDescending(product => Cosine(product.Embedding!, vector))
                .Take(topK)
                .Select(product => product.Id)
                .ToList();

            var scored = await SolrServer.Products.Where(product => product.Tag == _tag).Where(predicate)
                .SearchNearest(product => product.Embedding, vector, topK)
                .Take(topK)
                .ToScoredListAsync();

            var similarities = scored.Select(result => Cosine(result.Document.Embedding!, vector)).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(scored, Has.Count.EqualTo(expected.Count), "count");
                Assert.That(similarities, Is.Ordered.Descending, "closest first");
                Assert.That(scored.Select(result => (double)result.Score), Is.EqualTo(similarities.Select(similarity => (1 + similarity) / 2)).Within(1e-5), "score is (1 + cosine) / 2");
                Assert.That(scored.Count(result => expected.Contains(result.Document.Id)), Is.GreaterThanOrEqualTo(expected.Count - 1), "Solr's index is approximate, so allow one miss");
            });
            _found += scored.Count(result => expected.Contains(result.Document.Id));
            _expected += expected.Count;
        }

        [OneTimeTearDown]
        public void CheckOverallRecall()
        {
            Assert.That(_found, Is.GreaterThanOrEqualTo(_expected * 0.97), $"found {_found} of {_expected}");
        }

        private static IEnumerable<TestCaseData> Cases()
        {
            var random = new Random(19);
            var product = Expression.Parameter(typeof(Product), "product");
            for (var index = 0; index < CaseCount; index++)
            {
                var predicate = index % 3 == 0
                    ? Expression.Lambda<Func<Product, bool>>(Expression.Constant(true), product)
                    : Expression.Lambda<Func<Product, bool>>(LinqRandomConditionTests.CreateCondition(random, product, depth: random.Next(0, 2)), product);
                var vector = RandomVector(random);
                var topK = random.Next(1, 11);
                yield return new TestCaseData(predicate, vector, topK).SetArgDisplayNames($"{index}: top {topK}, {predicate.Body}");
            }
        }

        private static float[] RandomVector(Random random)
        {
            return Enumerable.Range(0, 3).Select(_ => (float)(random.NextDouble() * 2) - 1).ToArray();
        }

        private static double Cosine(float[] left, float[] right)
        {
            var dot = left.Zip(right, (a, b) => (double)a * b).Sum();
            return dot / (Math.Sqrt(left.Sum(a => (double)a * a)) * Math.Sqrt(right.Sum(b => (double)b * b)));
        }
    }
}
