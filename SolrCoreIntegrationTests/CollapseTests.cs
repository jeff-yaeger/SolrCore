namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;
    using SolrCore.Autocompletion;
    using SolrCore.Facets;
    using SolrCore.Linq;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class CollapseTests
    {
        private readonly string _tag = Guid.NewGuid().ToString("N");
        private readonly bool _useJsonContext;
        private List<Product> _products = null!;

        public CollapseTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        private ISolrRepository<string, Product> Products => SolrServer.GetProducts(_useJsonContext);

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            _products = new List<Product>
            {
                Create("Bike", 100, 1, "Red bike"),
                Create("Bike", 300, 2, "A red bike with a much longer description than the other one, so it scores lower", new Part { Name = "Bell", Price = 12 }),
                Create("Bike", 200, 3, "Blue bike"),
                Create("Bell", 10, 1, "Red bell"),
                Create("Bell", 20, 2),
                Create("Lock", 30, null),
                Create(null, 50, null),
                Create(null, 60, null)
            };
            var deleted = Create("Bike", 999, 2);
            await SolrServer.Products.AddRangeAsync(_products.Append(deleted), SolrCommit.Hard);
            await SolrServer.Products.UpdateAsync(new ProductUpdate { Id = deleted.Id, Active = new Set(false) }, SolrCommit.Hard);
        }

        [Test]
        public async Task CollapseBy_WithASort_KeepsTheFirstOfEachValueAndEveryProductWithoutOne()
        {
            var products = await Tagged().CollapseBy(product => product.Name).OrderByDescending(product => product.Price).ToListAsync();

            Assert.That(products.Select(product => product.Price), Is.EqualTo(new[] { 300, 60, 50, 30, 20 }));
        }

        [Test]
        public async Task CollapseBy_WithKeepOne_KeepsOneProductWithoutAValue()
        {
            var products = await Tagged().CollapseBy(product => product.Name, CollapseMissing.KeepOne).OrderByDescending(product => product.Price).ToListAsync();

            Assert.That(products.Select(product => product.Price), Is.EqualTo(new[] { 300, 60, 30, 20 }));
        }

        [Test]
        public async Task CollapseBy_WithLeaveOut_LeavesOutProductsWithoutAValue()
        {
            var products = await Tagged().CollapseBy(product => product.Name, CollapseMissing.LeaveOut).OrderByDescending(product => product.Price).ToListAsync();

            Assert.That(products.Select(product => product.Price), Is.EqualTo(new[] { 300, 30, 20 }));
        }

        [Test]
        public async Task CollapseBy_WithoutASort_KeepsTheLowestIdAmongEquallyRelevantProducts()
        {
            var products = await Tagged().CollapseBy(product => product.Name, CollapseMissing.LeaveOut).ToListAsync();

            var expected = _products.Where(product => product.Name != null)
                .GroupBy(product => product.Name)
                .Select(group => group.Select(product => product.Id).Min(StringComparer.Ordinal))
                .OrderBy(id => id, StringComparer.Ordinal);
            Assert.That(products.Select(product => product.Id).OrderBy(id => id, StringComparer.Ordinal), Is.EqualTo(expected));
        }

        [Test]
        public async Task CollapseBy_AnIntProperty_KeepsTheFirstOfEachNumber()
        {
            var products = await Tagged().CollapseBy(product => product.Quantity, CollapseMissing.LeaveOut).OrderBy(product => product.Price).ToListAsync();

            Assert.That(products.Select(product => product.Price), Is.EqualTo(new[] { 10, 20, 200 }));
        }

        [Test]
        public async Task ToResponseAsync_WithCollapsedProducts_ReturnsTheRestOfEachValueInTheSameOrder()
        {
            var response = await Tagged().CollapseBy(product => product.Name, includeCollapsed: 1).OrderBy(product => product.Price).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.Response.Docs.Select(product => product.Price), Is.EqualTo(new[] { 10, 30, 50, 60, 100 }));
                Assert.That(response.GetCollapsed("Bike").NumFound, Is.EqualTo(2));
                Assert.That(response.GetCollapsed("Bike").Docs.Select(product => product.Price), Is.EqualTo(new[] { 200 }));
                Assert.That(response.GetCollapsed("Bell").Docs.Select(product => product.Price), Is.EqualTo(new[] { 20 }));
                Assert.That(response.GetCollapsed("Lock").Docs, Is.Empty);
                Assert.That(response.GetCollapsed(null).Docs, Is.Empty);
            });
        }

        [Test]
        public async Task ToResponseAsync_WithKeepOneAndCollapsedProducts_ReturnsTheOtherProductsWithoutAValue()
        {
            var response = await Tagged().CollapseBy(product => product.Name, CollapseMissing.KeepOne, includeCollapsed: 5).OrderBy(product => product.Price).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.Response.Docs.Select(product => product.Price), Is.EqualTo(new[] { 10, 30, 50, 100 }));
                Assert.That(response.GetCollapsed(null).Docs.Select(product => product.Price), Is.EqualTo(new[] { 60 }));
                Assert.That(response.GetCollapsed("Bike").Docs.Select(product => product.Price), Is.EqualTo(new[] { 200, 300 }));
            });
        }

        [Test]
        public async Task CollapseBy_WithAnIntPropertyAndCollapsedProducts_FindsThemByTheNumber()
        {
            var response = await Tagged().CollapseBy(product => product.Quantity, includeCollapsed: 1).OrderBy(product => product.Price).ToResponseAsync();

            Assert.That(response.GetCollapsed(1.ToString(System.Globalization.CultureInfo.InvariantCulture)).Docs.Select(product => product.Price), Is.EqualTo(new[] { 100 }));
        }

        [Test]
        public async Task CountAsync_WithCollapseBy_CountsTheKeptProducts()
        {
            var count = await Tagged().CollapseBy(product => product.Name).CountAsync();

            Assert.That(count, Is.EqualTo(5));
        }

        [Test]
        public async Task CollapseBy_WithSkipAndTake_PagesThroughTheKeptProducts()
        {
            var products = await Tagged().CollapseBy(product => product.Name).OrderBy(product => product.Price).Skip(1).Take(2).ToListAsync();

            Assert.That(products.Select(product => product.Price), Is.EqualTo(new[] { 30, 50 }));
        }

        [Test]
        public async Task AsAsyncEnumerable_WithCollapseBy_ReadsEveryKeptProduct()
        {
            var prices = new List<double?>();
            await foreach (var product in Tagged().CollapseBy(product => product.Name, includeCollapsed: 3).OrderBy(product => product.Price).AsAsyncEnumerable(pageSize: 2))
            {
                prices.Add(product.Price);
            }

            Assert.That(prices, Is.EqualTo(new[] { 10, 30, 50, 60, 100 }));
        }

        [Test]
        public async Task FacetBy_WithCollapseBy_CountsOnlyTheKeptProducts()
        {
            var response = await Tagged().CollapseBy(product => product.Name, CollapseMissing.LeaveOut).FacetBy(product => product.Quantity).Take(0).ToResponseAsync();

            Assert.That(response.GetBuckets(product => product.Quantity).Sum(bucket => bucket.Count), Is.EqualTo(2));
        }

        [Test]
        public async Task CollapseBy_WithAWhere_CollapsesOnlyTheMatches()
        {
            var products = await Tagged().Where(product => product.Price < 250).CollapseBy(product => product.Name, CollapseMissing.LeaveOut).OrderByDescending(product => product.Price).ToListAsync();

            Assert.That(products.Select(product => product.Price), Is.EqualTo(new[] { 200, 30, 20 }));
        }

        [Test]
        public async Task AutocompleteAsync_AfterCollapseBy_CountsOnlyTheKeptProducts()
        {
            var completions = await Tagged().CollapseBy(product => product.Name, CollapseMissing.LeaveOut).AutocompleteAsync(product => product.Name, "b");

            Assert.That(completions, Is.EqualTo(new[] { new Completion("Bell", 1), new Completion("Bike", 1) }));
        }

        [Test]
        public async Task CollapseBy_ADoubleProperty_ThrowsSolrException()
        {
            var exception = await Assert.ThrowsAsync<SolrException>(() => Tagged().CollapseBy(product => product.Price).ToListAsync());

            Assert.That(exception!.SolrMessage, Does.Contain("String, Int or Float"));
        }

        [Test]
        public async Task CollapseBy_AListProperty_ThrowsSolrException()
        {
            var exception = await Assert.ThrowsAsync<SolrException>(() => Tagged().CollapseBy(product => product.Tags).ToListAsync());

            Assert.That(exception!.SolrMessage, Does.Contain("multivalued"));
        }

        [Test]
        public async Task CollapseBy_WithASearch_KeepsTheMostRelevantOfEachValue()
        {
            var products = await Tagged().Search(product => product.Description == "red").CollapseBy(product => product.Name).ToListAsync();

            Assert.That(products.Select(product => product.Price).Order(), Is.EqualTo(new[] { 10, 100 }));
        }

        [Test]
        public async Task ToScoredListAsync_WithCollapseBy_ReturnsTheKeptProductsWithTheirScores()
        {
            var scored = await Tagged().Search(product => product.Description == "red").CollapseBy(product => product.Name).ToScoredListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(scored.Select(document => document.Document.Price).Order(), Is.EqualTo(new[] { 10, 100 }));
                Assert.That(scored.All(document => document.Score > 0), Is.True);
            });
        }

        [Test]
        public async Task Highlight_WithCollapseBy_MarksTheWordInTheKeptProducts()
        {
            var response = await Tagged().Search(product => product.Description == "red").CollapseBy(product => product.Name).Highlight(product => product.Description).ToResponseAsync();

            var keptBike = response.Response.Docs.Single(product => product.Name == "Bike");
            Assert.That(response.GetSnippets(keptBike.Id, product => product.Description), Is.EqualTo(new[] { "<em>Red</em> bike" }));
        }

        [Test]
        public async Task IncludeChildren_WithCollapseBy_ReturnsThePartsOfTheKeptProducts()
        {
            var products = await Tagged().CollapseBy(product => product.Name, CollapseMissing.LeaveOut).OrderByDescending(product => product.Price).IncludeChildren(product => product.Parts).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(products.Select(product => product.Price), Is.EqualTo(new[] { 300, 30, 20 }));
                Assert.That(products[0].Parts!.Single().Name, Is.EqualTo("Bell"));
                Assert.That(products[1].Parts, Is.Null);
            });
        }

        [Test]
        public async Task Select_WithCollapseBy_ReturnsTheKeptValues()
        {
            var names = await Tagged().CollapseBy(product => product.Name, CollapseMissing.LeaveOut).OrderBy(product => product.Price).Select(product => product.Name).ToListAsync();

            Assert.That(names, Is.EqualTo(new[] { "Bell", "Lock", "Bike" }));
        }

        [Test]
        public async Task FirstOrDefaultAsync_WithCollapseBy_ReturnsTheFirstKeptProduct()
        {
            var first = await Tagged().CollapseBy(product => product.Name).OrderByDescending(product => product.Price).FirstOrDefaultAsync();

            Assert.That(first!.Price, Is.EqualTo(300));
        }

        [Test]
        public async Task CollapseBy_WithIgnoreDefaultQueries_CanKeepASoftDeletedProduct()
        {
            var products = await Tagged().IgnoreDefaultQueries().CollapseBy(product => product.Name, CollapseMissing.LeaveOut).OrderByDescending(product => product.Price).ToListAsync();

            Assert.That(products.Select(product => product.Price), Is.EqualTo(new[] { 999, 30, 20 }));
        }

        [Test]
        public async Task CollapseBy_WithTwoSorts_KeepsTheFirstInTheirCombinedOrder()
        {
            var products = await Tagged().CollapseBy(product => product.Name, CollapseMissing.LeaveOut).OrderBy(product => product.Quantity).ThenByDescending(product => product.Price).ToListAsync();

            Assert.That(products.Select(product => product.Price), Is.EqualTo(new[] { 30, 100, 10 }));
        }

        [Test]
        public async Task GetAsync_WithACollapseOfYourOwn_KeepsTheFirstInItsSortAndReturnsTheResultsInTheQueryBuildersSort()
        {
            var query = new QueryBuilder(
                new Q(new ByField(nameof(Product.Tag), _tag)),
                new Collapse(nameof(Product.Name), [new Sort(nameof(Product.Price), SortDirection.Desc)], CollapseMissing.LeaveOut, includeCollapsed: 1),
                new Sort(nameof(Product.Price)));

            var response = await Products.GetAsync(query);

            Assert.Multiple(() =>
            {
                Assert.That(response.Response.Docs.Select(product => product.Price), Is.EqualTo(new[] { 20, 30, 300 }));
                Assert.That(response.GetCollapsed("Bike").Docs.Select(product => product.Price), Is.EqualTo(new[] { 200 }));
            });
        }

        private Product Create(string? name, double price, int? quantity, string? description = null, Part? part = null)
        {
            // On SolrCloud, Solr only collapses products on the same shard, and ids that start the same way go to the same shard.
            return new Product
            {
                Id = $"{_tag}!{Guid.NewGuid()}",
                Tag = _tag,
                Name = name,
                Price = price,
                Quantity = quantity,
                Description = description,
                Parts = part == null ? null : new List<Part> { part }
            };
        }

        private SolrQuery<string, Product> Tagged()
        {
            return Products.Where(product => product.Tag == _tag);
        }
    }
}
