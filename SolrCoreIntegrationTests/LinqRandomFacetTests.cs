namespace SolrCoreIntegrationTests
{
    using System.Globalization;
    using System.Linq.Expressions;
    using Models;
    using SolrCore;
    using SolrCore.Facets;
    using SolrCore.Linq;

    // Runs the same facets and stats under random conditions, and expects the counts and numbers C# works out over the same products.
    public class LinqRandomFacetTests
    {
        private const int ConditionCount = 80;
        private const int ProductCount = 60;
        private const double RangeStart = -10;
        private const double RangeEnd = 30;
        private const double RangeGap = 10;

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private List<Product> _products = new();

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            var random = new Random(20261210);
            _products = Enumerable.Range(0, ProductCount).Select(_ => LinqRandomConditionTests.CreateProduct(random)).ToList();
            _products.ForEach(product => product.Tag = _tag);
            await SolrServer.Products.AddRangeAsync(_products, SolrCommit.Hard);
        }

        [TestCaseSource(nameof(Conditions))]
        public async Task FacetsAndStats_UnderARandomCondition_MatchWhatCSharpWorksOut(Expression<Func<Product, bool>> predicate)
        {
            var matches = _products.Where(predicate.Compile()).ToList();
            var prices = matches.Where(product => product.Price.HasValue).Select(product => product.Price!.Value).ToList();
            var quantities = matches.Where(product => product.Quantity.HasValue).Select(product => (double)product.Quantity!.Value).ToList();

            var response = await SolrServer.Products.Where(product => product.Tag == _tag).Where(predicate)
                .FacetBy(product => product.Name, TermsFacet.AllValues, subFacets: name => name.FacetStat(product => product.Price, FacetStatistic.Maximum))
                .FacetBy(product => product.Tags, TermsFacet.AllValues)
                .FacetByRange(product => product.Price, RangeStart, RangeEnd, RangeGap)
                .FacetByQuery("cheap", product => product.Price < 6)
                .FacetStat(product => product.Price, FacetStatistic.Minimum)
                .FacetStat(product => product.Price, FacetStatistic.Maximum)
                .FacetStat(product => product.Price, FacetStatistic.Sum)
                .FacetStat(product => product.Price, FacetStatistic.Average)
                .FacetStat(product => product.Price, FacetStatistic.DistinctCount)
                .FacetStat(product => product.Quantity, FacetStatistic.Sum)
                .Take(0)
                .ToResponseAsync();

            var names = response.GetBuckets(product => product.Name);
            var expectedNames = matches.Where(product => product.Name != null).GroupBy(product => product.Name!).ToDictionary(group => group.Key, group => (long)group.Count());
            var expectedHighestByName = matches.Where(product => product.Name != null).GroupBy(product => product.Name!)
                .ToDictionary(group => group.Key, group => group.Max(product => product.Price));
            var expectedTags = matches.SelectMany(product => product.Tags ?? new List<string>()).GroupBy(tag => tag).ToDictionary(group => group.Key, group => (long)group.Count());
            // Solr sends no range buckets when nothing matches.
            var expectedRanges = Enumerable.Range(0, matches.Count == 0 ? 0 : (int)((RangeEnd - RangeStart) / RangeGap))
                .Select(index => RangeStart + (index * RangeGap))
                .ToDictionary(start => start, start => (long)prices.Count(price => price >= start && price < start + RangeGap));

            Assert.Multiple(() =>
            {
                Assert.That(response.Response.NumFound, Is.EqualTo(matches.Count), "NumFound");
                Assert.That(names.ToDictionary(bucket => bucket.Value, bucket => bucket.Count), Is.EquivalentTo(expectedNames), "names");
                Assert.That(names.Select(bucket => bucket.Count), Is.Ordered.Descending, "most common name first");
                Assert.That(names.ToDictionary(bucket => bucket.Value, bucket => bucket.Facets.GetStat("MaximumPrice")), Is.EquivalentTo(expectedHighestByName), "highest price per name");
                Assert.That(response.GetBuckets(product => product.Tags).ToDictionary(bucket => bucket.Value, bucket => bucket.Count), Is.EquivalentTo(expectedTags), "tags");
                Assert.That(response.GetBuckets(product => product.Price).ToDictionary(bucket => double.Parse(bucket.Value, CultureInfo.InvariantCulture), bucket => bucket.Count), Is.EquivalentTo(expectedRanges), "price ranges");
                Assert.That(response.Facets.GetCount("cheap"), Is.EqualTo(matches.Count(product => product.Price < 6)), "cheap");
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.Minimum), Is.EqualTo(prices.Count == 0 ? null : prices.Min()), "minimum");
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.Maximum), Is.EqualTo(prices.Count == 0 ? null : prices.Max()), "maximum");
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.Sum), Is.EqualTo(matches.Count == 0 ? null : prices.Sum()).Within(1e-9), "sum is 0 like C#, unless nothing matches");
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.Average), Is.EqualTo(prices.Count == 0 ? null : prices.Average()).Within(1e-9), "average");
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.DistinctCount), Is.EqualTo(matches.Count == 0 ? null : prices.Distinct().Count()), "distinct count");
                Assert.That(response.GetStat(product => product.Quantity, FacetStatistic.Sum), Is.EqualTo(matches.Count == 0 ? null : quantities.Sum()), "quantity sum");
            });
        }

        private static IEnumerable<TestCaseData> Conditions()
        {
            var random = new Random(13);
            var product = Expression.Parameter(typeof(Product), "product");
            yield return new TestCaseData(Expression.Lambda<Func<Product, bool>>(Expression.Constant(true), product)).SetArgDisplayNames("0: everything");
            for (var index = 1; index < ConditionCount; index++)
            {
                var predicate = Expression.Lambda<Func<Product, bool>>(LinqRandomConditionTests.CreateCondition(random, product, depth: random.Next(0, 3)), product);
                yield return new TestCaseData(predicate).SetArgDisplayNames($"{index}: {predicate.Body}");
            }
        }
    }
}
