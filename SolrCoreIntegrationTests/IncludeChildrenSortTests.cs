namespace SolrCoreIntegrationTests
{
    using System.Linq.Expressions;
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    // Builds random Where, OrderBy, ThenBy, Skip and Take chains on Product.Parts from a fixed seed, and expects Solr to return the parts
    // the same chain gives in C#, in the same order. Strings are compared by character code, because that's how Solr sorts a string field.
    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class IncludeChildrenSortTests
    {
        private const int CaseCount = 80;
        private const int ProductCount = 12;
        private const int MostSubqueryChildren = 10_000;

        private static readonly string?[] Names = { "Bike", "bike", "Bell", "apple", "Zebra", "O'Brien", "a b", "10", "9", null };
        private static readonly double?[] Prices = { null, 0, -1, 5, 7.5, -1000.25, double.PositiveInfinity };

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private readonly bool _useJsonContext;
        private List<Product> _products = new();

        public IncludeChildrenSortTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        private ISolrRepository<string, Product> Products => SolrServer.GetProducts(_useJsonContext);

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            var random = new Random(20261208);
            _products = Enumerable.Range(0, ProductCount).Select(index => new Product
            {
                // A comma in the id checks that Solr looks the children up by the whole id.
                Id = index == 0 ? $"{_tag},with a comma" : Guid.NewGuid().ToString(),
                Tag = _tag,
                Name = $"Product {index}",
                Parts = CreateParts(random, partCount: index switch { 1 => 0, 2 => 1, _ => random.Next(2, 25) })
            }).ToList();
            await Products.AddRangeAsync(_products, SolrCommit.Hard);
        }

        [TestCaseSource(nameof(Cases))]
        public async Task IncludeChildren_WithARandomChain_ReturnsThePartsCSharpGives(ChildCase childCase)
        {
            var expected = _products.ToDictionary(product => product.Id, product => GetPartIdsInCSharp(product, childCase));
            var query = Products.Where(product => product.Tag == _tag).IncludeChildren(BuildChain(childCase, ordinal: false));

            var listed = await query.Take(ProductCount).ToListAsync();
            var paged = new List<Product>();
            await foreach (var product in query.AsAsyncEnumerable(pageSize: 5))
            {
                paged.Add(product);
            }

            Assert.Multiple(() =>
            {
                Assert.That(listed.ToDictionary(product => product.Id, GetPartIds), Is.EqualTo(expected), "ToListAsync");
                Assert.That(paged.ToDictionary(product => product.Id, GetPartIds), Is.EqualTo(expected), "AsAsyncEnumerable");
            });
        }

        [TestCaseSource(nameof(Cases))]
        public async Task Child_WithARandomCaseInQueryBuilder_ReturnsThePartsCSharpGives(ChildCase childCase)
        {
            var expected = _products.ToDictionary(product => product.Id, product => GetPartIdsInCSharp(product, childCase, includeMaxPrice: true));
            var tagged = new Q(new ByField<Product>(nameof(Product.Tag), _tag));

            var allFields = await Products.GetAsync(new QueryBuilder(tagged, new FL(BuildChild(childCase)), new Rows(ProductCount)));
            var listedFields = await Products.GetAsync(
                new QueryBuilder(tagged, new FL(new Fields<Product>(nameof(Product.Id), nameof(Product.Name)), BuildChild(childCase)), new Rows(ProductCount)));

            Assert.Multiple(() =>
            {
                Assert.That(allFields.Response.Docs.ToDictionary(product => product.Id, GetPartIds), Is.EqualTo(expected), "every parent field");
                Assert.That(listedFields.Response.Docs.ToDictionary(product => product.Id, GetPartIds), Is.EqualTo(expected), "listed parent fields");
            });
        }

        // Solr's [subquery] finds the children by the parent's id, so a sorted Child adds the id when the field list leaves it out.
        [Test]
        public async Task Child_WithASortAndAFieldListWithoutTheId_StillReturnsTheParts()
        {
            var product = _products.MaxBy(product => product.Parts?.Count ?? 0)!;
            var expected = product.Parts!.OrderBy(part => part.Price).Select(part => part.Id);
            var query = new QueryBuilder(
                new Q(new ByField("id", product.Id)),
                new FL(new Fields<Product>(nameof(Product.Name)), new Child(nameof(Product.Parts), new Sort<Part>(nameof(Part.Price)))));

            var response = await Products.GetAsync(query);

            Assert.That(response.Response.Docs.Single().Parts?.Select(part => part.Id), Is.EqualTo(expected));
        }

        [Test]
        public async Task IncludeChildren_WithASortAndOtherWaysToRead_SortsThePartsEveryTime()
        {
            var product = _products.Where(product => product.Parts?.Count > 3).MaxBy(product => product.Parts!.Count)!;
            var expected = product.Parts!.OrderByDescending(part => part.Price).ThenBy(part => part.Name, StringComparer.Ordinal).Skip(1).Take(3).Select(part => part.Id).ToList();
            var query = Products
                .Search(item => item.Id == product.Id)
                .IncludeChildren(item => item.Parts!.OrderByDescending(part => part.Price).ThenBy(part => part.Name).Skip(1).Take(3));

            var scored = await query.ToScoredListAsync();
            var selected = await query.Select(item => item.Parts!.Select(part => part.Id).ToList()).ToListAsync();
            var grouped = await query.GroupBy(item => item.Name).ToListAsync();
            var response = await query.ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(scored.Single().Document.Parts?.Select(part => part.Id), Is.EqualTo(expected), "ToScoredListAsync");
                Assert.That(scored.Single().Score, Is.GreaterThan(0));
                Assert.That(selected.Single(), Is.EqualTo(expected), "Select");
                Assert.That(grouped.Single().DocList.Docs.Single().Parts?.Select(part => part.Id), Is.EqualTo(expected), "GroupBy");
                Assert.That(response.Response.Docs.Single().Parts?.Select(part => part.Id), Is.EqualTo(expected), "ToResponseAsync");
            });
        }

        [Test]
        public async Task IncludeChildren_WithTwoSortedProperties_SortsEachOne()
        {
            var product = _products.MaxBy(product => product.Parts?.Count ?? 0)!;
            var cheapest = product.Parts!.OrderBy(part => part.Price).Take(2).Select(part => part.Id);
            var dearest = product.Parts!.OrderByDescending(part => part.Price).Take(2).Select(part => part.Id);

            var withBoth = await Products
                .Where(item => item.Id == product.Id)
                .IncludeChildren(item => item.Parts!.OrderBy(part => part.Price).Take(2))
                .FirstOrDefaultAsync();
            var replaced = await Products
                .Where(item => item.Id == product.Id)
                .IncludeChildren(item => item.Parts!.OrderBy(part => part.Price).Take(2))
                .IncludeChildren(item => item.Parts!.OrderByDescending(part => part.Price).Take(2))
                .FirstOrDefaultAsync();

            Assert.Multiple(() =>
            {
                Assert.That(withBoth?.Parts?.Select(part => part.Id), Is.EqualTo(cheapest));
                Assert.That(replaced?.Parts?.Select(part => part.Id), Is.EqualTo(dearest));
            });
        }

        // A sort or Skip uses Solr's [subquery], which needs a ceiling on SolrCloud, so it stops at 10,000 children unless Take asks for more.
        [Test]
        public async Task IncludeChildren_WithASortAndMoreChildrenThanTheCeiling_ReturnsTheCeilingUnlessTakeAsksForMore()
        {
            var tag = Guid.NewGuid().ToString("N");
            var product = new Product
            {
                Tag = tag,
                Name = "Train",
                Parts = Enumerable.Range(0, MostSubqueryChildren + 5).Select(index => new Part { Name = $"Car {index:D5}", Price = index }).ToList()
            };
            await Products.AddAsync(product, SolrCommit.Hard);
            var query = Products.Where(item => item.Tag == tag);

            var sorted = await query.IncludeChildren(item => item.Parts!.OrderByDescending(part => part.Price)).FirstOrDefaultAsync();
            var taken = await query.IncludeChildren(item => item.Parts!.OrderByDescending(part => part.Price).Take(MostSubqueryChildren + 5)).FirstOrDefaultAsync();
            var unsorted = await query.IncludeChildren(item => item.Parts).FirstOrDefaultAsync();

            Assert.Multiple(() =>
            {
                Assert.That(sorted?.Parts, Has.Count.EqualTo(MostSubqueryChildren));
                Assert.That(sorted?.Parts?[0].Price, Is.EqualTo(MostSubqueryChildren + 4));
                Assert.That(taken?.Parts, Has.Count.EqualTo(MostSubqueryChildren + 5));
                Assert.That(unsorted?.Parts, Has.Count.EqualTo(MostSubqueryChildren + 5));
            });
        }

        private static List<Part>? CreateParts(Random random, int partCount)
        {
            if (partCount == 0)
            {
                return null;
            }

            return Enumerable.Range(0, partCount).Select(_ => new Part { Name = Names[random.Next(Names.Length)], Price = Prices[random.Next(Prices.Length)] }).ToList();
        }

        private static IEnumerable<TestCaseData> Cases()
        {
            var random = new Random(8);
            for (var index = 0; index < CaseCount; index++)
            {
                var sort = new[] { nameof(Part.Name), nameof(Part.Price) }
                    .OrderBy(_ => random.Next())
                    .Take(random.Next(0, 3))
                    .Select(key => new SortKey(key, random.Next(2) == 0))
                    .ToArray();
                var childCase = new ChildCase(
                    random.Next(4) == 0 ? Names[random.Next(Names.Length - 1)] : null,
                    random.Next(3) == 0 ? Prices[random.Next(1, Prices.Length)] : null,
                    sort,
                    random.Next(3) == 0 ? random.Next(0, 6) : null,
                    random.Next(3) == 0 ? random.Next(1, 7) : null);
                yield return new TestCaseData(childCase).SetArgDisplayNames($"{index}: {childCase}");
            }
        }

        // The same chain the test sends to Solr, built as an expression. For the C# answer, strings get an ordinal comparer, because Solr sorts them by character code.
        // QueryBuilder's ByRange includes its end, so its answer keeps parts priced at the maximum.
        private static Expression<Func<Product, IEnumerable<Part>?>> BuildChain(ChildCase childCase, bool ordinal, bool includeMaxPrice = false)
        {
            var product = Expression.Parameter(typeof(Product), "product");
            var part = Expression.Parameter(typeof(Part), "part");
            Expression parts = Expression.Property(product, nameof(Product.Parts));
            if (childCase.Name != null)
            {
                var sameName = Expression.Equal(Expression.Property(part, nameof(Part.Name)), Expression.Constant(childCase.Name, typeof(string)));
                parts = Expression.Call(typeof(Enumerable), nameof(Enumerable.Where), new[] { typeof(Part) }, parts, Expression.Lambda<Func<Part, bool>>(sameName, part));
            }

            if (childCase.MaxPrice != null)
            {
                var price = Expression.Property(part, nameof(Part.Price));
                var maxPrice = Expression.Constant(childCase.MaxPrice, typeof(double?));
                var cheaper = includeMaxPrice ? Expression.LessThanOrEqual(price, maxPrice) : Expression.LessThan(price, maxPrice);
                parts = Expression.Call(typeof(Enumerable), nameof(Enumerable.Where), new[] { typeof(Part) }, parts, Expression.Lambda<Func<Part, bool>>(cheaper, part));
            }

            for (var index = 0; index < childCase.Sort.Length; index++)
            {
                var key = childCase.Sort[index];
                var method = (index == 0 ? "OrderBy" : "ThenBy") + (key.Descending ? "Descending" : string.Empty);
                var property = Expression.Property(part, key.Property);
                var keySelector = Expression.Lambda(property, part);
                parts = ordinal && property.Type == typeof(string)
                    ? Expression.Call(typeof(Enumerable), method, new[] { typeof(Part), property.Type }, parts, keySelector, Expression.Constant(StringComparer.Ordinal, typeof(IComparer<string>)))
                    : Expression.Call(typeof(Enumerable), method, new[] { typeof(Part), property.Type }, parts, keySelector);
            }

            if (childCase.Skip != null)
            {
                parts = Expression.Call(typeof(Enumerable), nameof(Enumerable.Skip), new[] { typeof(Part) }, parts, Expression.Constant(childCase.Skip.Value));
            }

            if (childCase.Take != null)
            {
                parts = Expression.Call(typeof(Enumerable), nameof(Enumerable.Take), new[] { typeof(Part) }, parts, Expression.Constant(childCase.Take.Value));
            }

            return Expression.Lambda<Func<Product, IEnumerable<Part>?>>(parts, product);
        }

        // Solr leaves the property out when no part matches, so an empty list is null here too.
        private static List<string>? GetPartIdsInCSharp(Product product, ChildCase childCase, bool includeMaxPrice = false)
        {
            if (product.Parts == null)
            {
                return null;
            }

            var ids = BuildChain(childCase, ordinal: true, includeMaxPrice).Compile()(product)!.Select(part => part.Id).ToList();
            return ids.Count == 0 ? null : ids;
        }

        // The same case written with QueryBuilder parts: each filter in its own ChildFilter, a Sort for each key, Start for Skip and Limit for Take.
        private static Child BuildChild(ChildCase childCase)
        {
            var parts = new List<IQuery>();
            if (childCase.Name != null)
            {
                parts.Add(new ChildFilter(new ByField<Part>(nameof(Part.Name), childCase.Name)));
            }

            if (childCase.MaxPrice != null)
            {
                parts.Add(new ChildFilter(new ByRange<Part>(nameof(Part.Price), null, childCase.MaxPrice)));
            }

            parts.AddRange(childCase.Sort.Select(key => new Sort<Part>(key.Property, key.Descending ? SortDirection.Desc : SortDirection.Asc)));
            if (childCase.Skip != null)
            {
                parts.Add(new Start(childCase.Skip.Value));
            }

            if (childCase.Take != null)
            {
                parts.Add(new Limit(childCase.Take.Value));
            }

            return new Child(nameof(Product.Parts), parts.ToArray());
        }

        private static List<string>? GetPartIds(Product product)
        {
            return product.Parts?.Select(part => part.Id).ToList();
        }

        public sealed record SortKey(string Property, bool Descending)
        {
            public override string ToString()
            {
                return Descending ? $"{Property} desc" : Property;
            }
        }

        public sealed record ChildCase(string? Name, double? MaxPrice, SortKey[] Sort, int? Skip, int? Take)
        {
            public override string ToString()
            {
                return $"name {Name ?? "any"}, under {MaxPrice?.ToString() ?? "any"}, sort [{string.Join(", ", Sort.Select(key => key.ToString()))}], skip {Skip?.ToString() ?? "-"}, take {Take?.ToString() ?? "-"}";
            }
        }
    }
}
