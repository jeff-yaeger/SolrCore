namespace SolrCoreIntegrationTests
{
    using System.Linq.Expressions;
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    public class LinqQueryTests
    {
        private static readonly string?[] NamesIncludingMissing = { "Bike", "Bell", null };
        private static readonly DateTime March = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime April = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);

        private readonly string _catalogTag = Guid.NewGuid().ToString("N");
        private List<Product> _catalog = new();

        [OneTimeSetUp]
        public async Task AddCatalogAsync()
        {
            _catalog = new List<Product>
            {
                NewProduct("Bike", price: 100, quantity: 5, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), "red", "sport"),
                NewProduct("Bell", price: 5, quantity: 50, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), "red"),
                NewProduct("Basket", price: 20, quantity: null, March),
                NewProduct("Chain", price: 20, quantity: 0, March.AddHours(12), "sport"),
                NewProduct(null, price: null, quantity: 1, April),
                NewProduct("Red Bike", price: 150.5, quantity: 2, April.AddDays(3), "red"),
                NewProduct("a:b (c)", price: 1.25, quantity: 7, April.AddMonths(1)),
                NewProduct("Bicycle", price: 30, quantity: 3, March.AddDays(-1))
            };
            await SolrServer.Products.AddRangeAsync(_catalog, SolrCommit.Hard);
        }

        [TestCaseSource(nameof(Predicates))]
        public async Task Where_WithAPredicate_ReturnsWhatTheSameCSharpReturns(Expression<Func<Product, bool>> predicate)
        {
            var expected = _catalog.Where(predicate.Compile()).Select(product => product.Id).ToList();

            var products = await Catalog().Where(predicate).Take(100).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(expected, Is.Not.Empty.And.Count.LessThan(_catalog.Count), "Each case should match some products but not all, or it proves nothing.");
                Assert.That(products.Select(product => product.Id), Is.EquivalentTo(expected));
            });
        }

        private static IEnumerable<TestCaseData> Predicates()
        {
            yield return Case(product => product.Name == "Bike", "equals");
            yield return Case(product => product.Name != "Bike", "not equals, including a missing name");
            yield return Case(product => product.Price > 20, "greater than");
            yield return Case(product => product.Price >= 20, "at least");
            yield return Case(product => product.Price < 20, "less than");
            yield return Case(product => product.Price <= 20, "at most");
            yield return Case(product => 20 < product.Price, "value on the left");
            yield return Case(product => product.Price != 20, "not equals a number, including a missing price");
            yield return Case(product => !(product.Price > 20), "not greater than, including a missing price");
            yield return Case(product => product.Name == null, "missing");
            yield return Case(product => product.Name != null, "not missing");
            yield return Case(product => product.Quantity.HasValue, "HasValue");
            yield return Case(product => product.Quantity > 2, "nullable greater than");
            yield return Case(product => product.Quantity == 0, "zero");
            yield return Case(product => product.Name == "Bike" || product.Price < 10, "or");
            yield return Case(product => product.Price >= 20 && product.Price <= 100 && !(product.Name == "Chain"), "range without one name");
            yield return Case(product => product.Name != null && product.Name.StartsWith("B"), "StartsWith");
            yield return Case(product => product.Name != null && product.Name.StartsWith("Red B"), "StartsWith with a space");
            yield return Case(product => product.Name == "a:b (c)", "special characters");
            yield return Case(product => product.CreatedDate >= March && product.CreatedDate < April, "date range");
            yield return Case(product => product.Tags != null && product.Tags.Contains("red"), "field with more than one value");
            yield return Case(product => NamesIncludingMissing.Contains(product.Name), "one of several names, or missing");
            yield return Case(product => !product.Active || product.Name == "Bell", "negated boolean");
        }

        [Test]
        public async Task OrderBy_WithThenByDescendingSkipAndTake_ReturnsTheSamePageAsCSharp()
        {
            var expected = _catalog
                .Where(product => product.Price != null)
                .OrderBy(product => product.Price)
                .ThenByDescending(product => product.Name, StringComparer.Ordinal)
                .Skip(1)
                .Take(3)
                .Select(product => product.Name);

            var page = await Catalog()
                .Where(product => product.Price != null)
                .OrderBy(product => product.Price)
                .ThenByDescending(product => product.Name)
                .Skip(1)
                .Take(3)
                .ToListAsync();

            Assert.That(page.Select(product => product.Name), Is.EqualTo(expected));
        }

        [Test]
        public async Task CountAnyAndFirstOrDefault_WhenCalled_MatchTheCatalog()
        {
            var redCount = await Catalog().Where(product => product.Tags!.Contains("red")).CountAsync();
            var anyUnicycles = await Catalog().Where(product => product.Name == "Unicycle").AnyAsync();
            var cheapest = await Catalog().Where(product => product.Price != null).OrderBy(product => product.Price).FirstOrDefaultAsync();

            Assert.Multiple(() =>
            {
                Assert.That(redCount, Is.EqualTo(3));
                Assert.That(anyUnicycles, Is.False);
                Assert.That(cheapest?.Name, Is.EqualTo("a:b (c)"));
            });
        }

        [Test]
        public async Task Where_MixedWithSolrCoreQueries_AppliesBoth()
        {
            var products = await Catalog()
                .Where(product => product.Price > 10)
                .Where(new Raw("name_s:B*"))
                .ToListAsync();

            Assert.That(products.Select(product => product.Name), Is.EquivalentTo(new[] { "Bike", "Basket", "Bicycle" }));
        }

        [Test]
        public async Task Search_WhenUsedInsteadOfWhere_ReturnsTheSameProducts()
        {
            var searched = await SolrServer.Products.Search(product => product.Tag == _catalogTag && product.Price > 20).Take(100).ToListAsync();
            var filtered = await Catalog().Where(product => product.Price > 20).Take(100).ToListAsync();

            Assert.That(searched.Select(product => product.Id), Is.EquivalentTo(filtered.Select(product => product.Id)));
        }

        [Test]
        public async Task ToQueryBuilder_WhenPassedToGetAsync_ReturnsTheSameProducts()
        {
            var query = Catalog().Where(product => product.Quantity > 2).OrderBy(product => product.Quantity);

            var fromGetAsync = await SolrServer.Products.GetAsync(query.ToQueryBuilder());
            var fromLinq = await query.ToListAsync();

            Assert.That(fromGetAsync.Response.Docs.Select(product => product.Id), Is.EqualTo(fromLinq.Select(product => product.Id)));
        }

        [Test]
        public async Task Where_WhenAProductIsSoftDeleted_LeavesItOutUnlessDefaultQueriesAreIgnored()
        {
            var tag = Guid.NewGuid().ToString("N");
            var kept = new Product { Tag = tag, Name = "Kept" };
            var deleted = new Product { Tag = tag, Name = "Deleted" };
            await SolrServer.Products.AddRangeAsync(new[] { kept, deleted }, SolrCommit.Soft);
            await SolrServer.Products.DeleteAsync<Product>(deleted.Id, SolrCommit.Soft);

            var active = await SolrServer.Products.Where(product => product.Tag == tag).ToListAsync();
            var everything = await SolrServer.Products.Where(product => product.Tag == tag).IgnoreDefaultQueries().ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(active.Select(product => product.Name), Is.EqualTo(new[] { "Kept" }));
                Assert.That(everything.Select(product => product.Name), Is.EquivalentTo(new[] { "Kept", "Deleted" }));
            });
        }

        [Test]
        public async Task Where_WithParentWhich_FindsParentsByTheirParts()
        {
            var tag = Guid.NewGuid().ToString("N");
            var withExpensivePart = new Product { Tag = tag, Name = "Expensive", Parts = new List<Part> { new Part { Name = "Frame", Price = 500 } } };
            var withCheapPart = new Product { Tag = tag, Name = "Cheap", Parts = new List<Part> { new Part { Name = "Bell", Price = 5 } } };
            await SolrServer.Products.AddRangeAsync(new[] { withExpensivePart, withCheapPart }, SolrCommit.Soft);

            var products = await SolrServer.Products
                .Where(product => product.Tag == tag)
                .Where(new ParentWhich(plusNestPath: new PlusNestPath(
                    new NestPath(Product.Translations[nameof(Product.Parts)]),
                    new ByRange<Part>(nameof(Part.Price), 100, null))))
                .ToListAsync();

            Assert.That(products.Select(product => product.Name), Is.EqualTo(new[] { "Expensive" }));
        }

        private SolrQuery<string, Product> Catalog()
        {
            return SolrServer.Products.Where(product => product.Tag == _catalogTag);
        }

        private Product NewProduct(string? name, double? price, int? quantity, DateTime createdDate, params string[] tags)
        {
            return new Product
            {
                Tag = _catalogTag,
                Name = name,
                Price = price,
                Quantity = quantity,
                CreatedDate = createdDate,
                Tags = tags.Length == 0 ? null : tags.ToList()
            };
        }

        private static TestCaseData Case(Expression<Func<Product, bool>> predicate, string name)
        {
            return new TestCaseData(predicate).SetArgDisplayNames(name);
        }
    }
}
