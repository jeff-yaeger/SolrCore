namespace SolrCoreIntegrationTests
{
    using System.Linq.Expressions;
    using Models;
    using SolrCore;
    using SolrCore.Linq;

    // Builds random OrderBy and ThenBy chains from a fixed seed, and expects Solr to put the products in the order C# does.
    // Strings are compared by character code, because that's how Solr sorts a string field.
    public class LinqRandomSortTests
    {
        private const int SortCount = 120;
        private const int ProductCount = 30;

        private static readonly string?[] Names = { "Bike", "bike", "Bell", "apple", "Apple", "Zebra", "b", "O'Brien", "a b", "a-b", "10", "9", null };
        private static readonly double?[] Prices = { null, 0, -1, 5, 7.5, 1e-9, -1000.25, double.PositiveInfinity, double.NegativeInfinity };
        private static readonly int?[] Quantities = { null, 0, -3, 2, int.MaxValue, int.MinValue };
        private static readonly DateTime[] Dates =
        {
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 1, 1, 0, 0, 0, 1, DateTimeKind.Utc),
            new DateTime(1999, 12, 31, 23, 59, 59, DateTimeKind.Utc),
            new DateTime(1, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };

        private static readonly string[] Keys = { nameof(Product.Name), nameof(Product.Price), nameof(Product.Quantity), nameof(Product.CreatedDate), nameof(Product.Active) };
        private static readonly Comparer<object?> CSharpOrder = Comparer<object?>.Create(Compare);

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private List<Product> _products = new();

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            var random = new Random(20261209);
            _products = Enumerable.Range(0, ProductCount).Select(_ => new Product
            {
                Tag = _tag,
                Name = Names[random.Next(Names.Length)],
                Price = Prices[random.Next(Prices.Length)],
                Quantity = Quantities[random.Next(Quantities.Length)],
                CreatedDate = Dates[random.Next(Dates.Length)],
                Active = random.Next(2) == 0
            }).ToList();
            await SolrServer.Products.AddRangeAsync(_products, SolrCommit.Hard);
        }

        [TestCaseSource(nameof(Sorts))]
        public async Task OrderBy_WithARandomSort_ReturnsTheOrderCSharpGives(SortKey[] sort)
        {
            var expected = SortInCSharp(sort).Select(product => product.Id).ToList();

            var query = SortInSolr(sort);
            var listed = await query.Take(ProductCount).ToListAsync();
            var paged = new List<Product>();
            await foreach (var product in query.AsAsyncEnumerable(pageSize: 7))
            {
                paged.Add(product);
            }

            Assert.Multiple(() =>
            {
                Assert.That(listed.Select(product => product.Id), Is.EqualTo(expected), "ToListAsync");
                Assert.That(paged.Select(product => product.Id), Is.EqualTo(expected), "AsAsyncEnumerable");
            });
        }

        private static IEnumerable<TestCaseData> Sorts()
        {
            var random = new Random(11);
            for (var index = 0; index < SortCount; index++)
            {
                var sort = Keys.OrderBy(_ => random.Next()).Take(random.Next(1, 4)).Select(key => new SortKey(key, random.Next(2) == 0)).ToArray();
                yield return new TestCaseData((object)sort).SetArgDisplayNames($"{index}: {string.Join(", ", sort.Select(key => key.ToString()))}");
            }
        }

        private static int Compare(object? left, object? right)
        {
            if (left == null || right == null)
            {
                return left == null ? (right == null ? 0 : -1) : 1;
            }

            return left is string text ? string.CompareOrdinal(text, (string)right) : ((IComparable)left).CompareTo(right);
        }

        private static object? Read(Product product, string key)
        {
            return typeof(Product).GetProperty(key)!.GetValue(product);
        }

        private IEnumerable<Product> SortInCSharp(SortKey[] sort)
        {
            IOrderedEnumerable<Product>? ordered = null;
            foreach (var key in sort)
            {
                ordered = (ordered, key.Descending) switch
                {
                    (null, false) => _products.OrderBy(product => Read(product, key.Property), CSharpOrder),
                    (null, true) => _products.OrderByDescending(product => Read(product, key.Property), CSharpOrder),
                    (_, false) => ordered.ThenBy(product => Read(product, key.Property), CSharpOrder),
                    (_, true) => ordered.ThenByDescending(product => Read(product, key.Property), CSharpOrder)
                };
            }

            return ordered!.ThenBy(product => product.Id, StringComparer.Ordinal);
        }

        private SolrQuery<string, Product> SortInSolr(SortKey[] sort)
        {
            var query = SolrServer.Products.Where(product => product.Tag == _tag);
            for (var index = 0; index < sort.Length; index++)
            {
                var methodName = (index == 0 ? "OrderBy" : "ThenBy") + (sort[index].Descending ? "Descending" : string.Empty);
                var property = typeof(Product).GetProperty(sort[index].Property)!;
                var parameter = Expression.Parameter(typeof(Product), "product");
                var field = Expression.Lambda(Expression.Property(parameter, property), parameter);
                var method = typeof(SolrQuery<string, Product>).GetMethod(methodName)!.MakeGenericMethod(property.PropertyType);
                query = (SolrQuery<string, Product>)method.Invoke(query, new object[] { field })!;
            }

            return query.ThenBy(product => product.Id);
        }

        public record SortKey(string Property, bool Descending)
        {
            public override string ToString()
            {
                return Descending ? $"{Property} desc" : Property;
            }
        }
    }
}
