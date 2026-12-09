namespace SolrCoreIntegrationTests
{
    using System.Globalization;
    using System.Linq.Expressions;
    using Models;
    using SolrCore;
    using SolrCore.Linq;

    // Groups the results of random conditions and sorts, and expects the groups, their order and their documents that C# gives.
    public class LinqRandomGroupTests
    {
        private const int CaseCount = 80;
        private const int ProductCount = 60;

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private List<Product> _products = new();

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            var random = new Random(20261211);
            _products = Enumerable.Range(0, ProductCount).Select(_ => LinqRandomConditionTests.CreateProduct(random)).ToList();
            _products.ForEach(product => product.Tag = _tag);
            await SolrServer.Products.AddRangeAsync(_products, SolrCommit.Hard);
        }

        [TestCaseSource(nameof(Cases))]
        public async Task GroupBy_WithARandomConditionAndSort_ReturnsTheGroupsCSharpGives(Expression<Func<Product, bool>> predicate, bool byName, bool sortByPrice, bool descending, int perGroup)
        {
            var sorted = SortInCSharp(_products.Where(predicate.Compile()), sortByPrice, descending).ToList();
            var expected = sorted
                .GroupBy(product => byName ? product.Name : product.Quantity?.ToString(CultureInfo.InvariantCulture))
                .Select(group => (Value: group.Key, NumFound: group.Count(), Ids: group.Take(perGroup).Select(product => product.Id).ToList()))
                .ToList();

            var query = SortInSolr(SolrServer.Products.Where(product => product.Tag == _tag).Where(predicate), sortByPrice, descending);
            var grouped = byName ? query.GroupBy(product => product.Name, perGroup) : query.GroupBy(product => product.Quantity, perGroup);
            var groups = await grouped.Take(ProductCount).ToListAsync();
            var count = await grouped.CountAsync();

            Assert.Multiple(() =>
            {
                Assert.That(groups.Select(group => group.Value), Is.EqualTo(expected.Select(group => group.Value)), "group order");
                Assert.That(groups.Select(group => group.DocList.NumFound), Is.EqualTo(expected.Select(group => (long)group.NumFound)), "NumFound");
                Assert.That(groups.Select(group => group.DocList.Docs.Select(product => product.Id).ToList()), Is.EqualTo(expected.Select(group => group.Ids)), "documents");
                if (!SolrServer.IsSolrCloud)
                {
                    Assert.That(count, Is.EqualTo(expected.Count), "CountAsync");
                }
            });
        }

        private static IEnumerable<TestCaseData> Cases()
        {
            var random = new Random(17);
            var product = Expression.Parameter(typeof(Product), "product");
            for (var index = 0; index < CaseCount; index++)
            {
                var predicate = index == 0
                    ? Expression.Lambda<Func<Product, bool>>(Expression.Constant(true), product)
                    : Expression.Lambda<Func<Product, bool>>(LinqRandomConditionTests.CreateCondition(random, product, depth: random.Next(0, 2)), product);
                var byName = random.Next(2) == 0;
                var sortByPrice = random.Next(2) == 0;
                var descending = random.Next(2) == 0;
                var perGroup = random.Next(1, 4);
                yield return new TestCaseData(predicate, byName, sortByPrice, descending, perGroup)
                    .SetArgDisplayNames($"{index}: by {(byName ? "Name" : "Quantity")}, sort {(sortByPrice ? "Price" : "CreatedDate")}{(descending ? " desc" : string.Empty)}, {perGroup} per group, {predicate.Body}");
            }
        }

        private static IEnumerable<Product> SortInCSharp(IEnumerable<Product> products, bool sortByPrice, bool descending)
        {
            var ordered = (sortByPrice, descending) switch
            {
                (true, false) => products.OrderBy(product => product.Price),
                (true, true) => products.OrderByDescending(product => product.Price),
                (false, false) => products.OrderBy(product => product.CreatedDate),
                (false, true) => products.OrderByDescending(product => product.CreatedDate)
            };
            return ordered.ThenBy(product => product.Id, StringComparer.Ordinal);
        }

        private static SolrQuery<string, Product> SortInSolr(SolrQuery<string, Product> query, bool sortByPrice, bool descending)
        {
            var ordered = (sortByPrice, descending) switch
            {
                (true, false) => query.OrderBy(product => product.Price),
                (true, true) => query.OrderByDescending(product => product.Price),
                (false, false) => query.OrderBy(product => product.CreatedDate),
                (false, true) => query.OrderByDescending(product => product.CreatedDate)
            };
            return ordered.ThenBy(product => product.Id);
        }
    }
}
