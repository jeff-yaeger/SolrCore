namespace SolrCoreIntegrationTests
{
    using System.Globalization;
    using System.Linq.Expressions;
    using Models;
    using SolrCore;
    using SolrCore.Facets;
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
        private List<Product> _productsWithParts = new();
        private string? _productsWithPartsTag;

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

        [Test]
        public async Task AsAsyncEnumerable_WhenPricesTieAcrossPages_ReturnsEveryProductOnceInOrder()
        {
            var expected = _catalog
                .Where(product => product.Price != null)
                .OrderBy(product => product.Price)
                .ThenBy(product => product.Id, StringComparer.Ordinal)
                .Select(product => product.Id)
                .ToList();

            var ids = await ReadIdsAsync(Catalog().Where(product => product.Price != null).OrderBy(product => product.Price).AsAsyncEnumerable(pageSize: 3));

            Assert.That(ids, Is.EqualTo(expected));
        }

        [Test]
        public async Task AsAsyncEnumerable_WithASearchAndNoSort_ReturnsEveryMatch()
        {
            var expected = _catalog.Where(product => product.Price > 10).Select(product => product.Id);

            var ids = await ReadIdsAsync(SolrServer.Products.Search(product => product.Tag == _catalogTag && product.Price > 10).AsAsyncEnumerable(pageSize: 2));

            Assert.That(ids, Is.EquivalentTo(expected));
        }

        [Test]
        public async Task AsAsyncEnumerable_WithTake_StopsAfterThatManyProducts()
        {
            var ids = await ReadIdsAsync(Catalog().OrderBy(product => product.Name).Take(5).AsAsyncEnumerable(pageSize: 2));

            Assert.Multiple(() =>
            {
                Assert.That(ids, Has.Count.EqualTo(5));
                Assert.That(ids, Is.Unique);
            });
        }

        [Test]
        public async Task FacetBy_WithTermsFacets_CountsTheSameAsCSharp()
        {
            var expectedTags = _catalog
                .SelectMany(product => product.Tags ?? new List<string>())
                .GroupBy(tag => tag)
                .Select(group => new FacetBucket(group.Key, group.Count()))
                .OrderByDescending(bucket => bucket.Count);

            var response = await Catalog().FacetBy(product => product.Tags).FacetBy(product => product.Name, TermsFacet.AllValues).Take(0).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.Facets.Count, Is.EqualTo(_catalog.Count));
                Assert.That(response.GetBuckets(product => product.Tags), Is.EqualTo(expectedTags));
                Assert.That(response.GetBuckets(product => product.Name), Has.Count.EqualTo(_catalog.Count(product => product.Name != null)));
                Assert.That(response.Response.Docs, Is.Empty);
            });
        }

        [Test]
        public async Task FacetByRange_WithPrices_CountsEachRangeLikeCSharp()
        {
            var starts = new[] { 0.0, 50.0, 100.0, 150.0 };
            var expected = starts.Select(start => new FacetBucket(start.ToString("0.0", CultureInfo.InvariantCulture), _catalog.Count(product => product.Price >= start && product.Price < start + 50)));

            var response = await Catalog().FacetByRange(product => product.Price, 0, 200, 50).Take(0).ToResponseAsync();

            Assert.That(response.GetBuckets(product => product.Price), Is.EqualTo(expected));
        }

        [Test]
        public async Task FacetByRange_WithMonths_CountsEachMonthLikeCSharp()
        {
            var months = Enumerable.Range(0, 6).Select(month => new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(month)).ToArray();
            var expected = months.Select(month => new FacetBucket(month.ToSolrValue(), _catalog.Count(product => product.CreatedDate >= month && product.CreatedDate < month.AddMonths(1))));

            var response = await Catalog().FacetByRange(product => product.CreatedDate, months[0], months[^1].AddMonths(1), "+1MONTH").Take(0).ToResponseAsync();

            Assert.That(response.GetBuckets(product => product.CreatedDate), Is.EqualTo(expected));
        }

        [Test]
        public async Task FacetBy_WithSubFacets_CountsInsideEachBucketLikeCSharp()
        {
            var starts = new[] { 0.0, 50.0, 100.0, 150.0 };

            var response = await Catalog()
                .FacetBy(product => product.Tags, subFacets: tag => tag
                    .FacetByRange(product => product.Price, 0, 200, 50)
                    .FacetByQuery("cheap", product => product.Price < 10))
                .Take(0)
                .ToResponseAsync();

            var buckets = response.GetBuckets(product => product.Tags);
            Assert.Multiple(() =>
            {
                Assert.That(buckets.Select(bucket => bucket.Value), Is.EquivalentTo(new[] { "red", "sport" }));
                foreach (var bucket in buckets)
                {
                    var tagged = _catalog.Where(product => product.Tags != null && product.Tags.Contains(bucket.Value)).ToList();
                    var expectedRanges = starts.Select(start => new FacetBucket(start.ToString("0.0", CultureInfo.InvariantCulture), tagged.Count(product => product.Price >= start && product.Price < start + 50)));
                    Assert.That(bucket.Facets.GetBuckets(nameof(Product.Price)), Is.EqualTo(expectedRanges), bucket.Value);
                    Assert.That(bucket.Facets.GetCount("cheap"), Is.EqualTo(tagged.Count(product => product.Price < 10)), bucket.Value);
                }
            });
        }

        [Test]
        public async Task FacetByQuery_WhenCalled_CountsTheMatchesLikeCSharp()
        {
            var response = await Catalog().FacetByQuery("cheap", product => product.Price < 10).Take(0).ToResponseAsync();

            Assert.That(response.Facets.GetCount("cheap"), Is.EqualTo(_catalog.Count(product => product.Price < 10)));
        }

        [Test]
        public async Task GetAsync_WithAJsonFacetOnAPropertyName_ReturnsTheBuckets()
        {
            var query = new QueryBuilder(
                new FQ(new ByField(nameof(Product.Tag), _catalogTag)),
                new Rows(0),
                new JsonFacet(new TermsFacet("tags", nameof(Product.Tags))));

            var response = await SolrServer.Products.GetAsync(query);

            Assert.That(response.Facets.GetBuckets("tags").Select(bucket => bucket.Value), Is.EquivalentTo(new[] { "red", "sport" }));
        }

        [Test]
        public async Task FacetBy_WhenItExcludesATaggedFilter_CountsAsIfThatFilterWereNotThere()
        {
            var expectedAllTags = _catalog
                .SelectMany(product => product.Tags ?? new List<string>())
                .GroupBy(tag => tag)
                .Select(group => new FacetBucket(group.Key, group.Count()))
                .OrderByDescending(bucket => bucket.Count);
            var redProducts = _catalog.Where(product => product.Tags != null && product.Tags.Contains("red")).ToList();

            var response = await Catalog()
                .Where(product => product.Tags!.Contains("red"), tag: "tags")
                .FacetBy(product => product.Tags, excludeTag: "tags")
                .FacetByQuery("cheapRed", product => product.Price < 10)
                .Take(100)
                .ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.Response.Docs.Select(product => product.Id), Is.EquivalentTo(redProducts.Select(product => product.Id)));
                Assert.That(response.GetBuckets(product => product.Tags), Is.EqualTo(expectedAllTags));
                Assert.That(response.Facets.GetCount("cheapRed"), Is.EqualTo(redProducts.Count(product => product.Price < 10)));
            });
        }

        [Test]
        public async Task FacetBy_WhenItExcludesATaggedFilter_StillLeavesOutSoftDeletedProducts()
        {
            var tag = Guid.NewGuid().ToString("N");
            var red = new Product { Tag = tag, Name = "Red", Tags = new List<string> { "red" } };
            var blue = new Product { Tag = tag, Name = "Blue", Tags = new List<string> { "blue" } };
            var deletedBlue = new Product { Tag = tag, Name = "Deleted blue", Tags = new List<string> { "blue" } };
            await SolrServer.Products.AddRangeAsync(new[] { red, blue, deletedBlue }, SolrCommit.Soft);
            await SolrServer.Products.DeleteAsync<Product>(deletedBlue.Id, SolrCommit.Soft);

            var response = await SolrServer.Products
                .Where(product => product.Tag == tag)
                .Where(product => product.Tags!.Contains("red"), tag: "color")
                .FacetBy(product => product.Tags, excludeTag: "color")
                .Take(0)
                .ToResponseAsync();

            Assert.That(response.GetBuckets(product => product.Tags), Is.EquivalentTo(new[] { new FacetBucket("red", 1), new FacetBucket("blue", 1) }));
        }

        [Test]
        public async Task Where_WithATaggedParentWhich_IsAcceptedAndCanBeExcluded()
        {
            var tag = Guid.NewGuid().ToString("N");
            var withExpensivePart = new Product { Tag = tag, Name = "Expensive", Parts = new List<Part> { new Part { Name = "Frame", Price = 500 } } };
            var withCheapPart = new Product { Tag = tag, Name = "Cheap", Parts = new List<Part> { new Part { Name = "Bell", Price = 5 } } };
            await SolrServer.Products.AddRangeAsync(new[] { withExpensivePart, withCheapPart }, SolrCommit.Soft);

            var response = await SolrServer.Products
                .Where(product => product.Tag == tag)
                .Where(new ParentWhich(plusNestPath: new PlusNestPath(
                    new NestPath(Product.Translations[nameof(Product.Parts)]),
                    new ByRange<Part>(nameof(Part.Price), 100, null))), tag: "parts")
                .FacetBy(product => product.Name, excludeTag: "parts")
                .ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.Response.Docs.Select(product => product.Name), Is.EqualTo(new[] { "Expensive" }));
                Assert.That(response.GetBuckets(product => product.Name).Select(bucket => bucket.Value), Is.EquivalentTo(new[] { "Expensive", "Cheap" }));
            });
        }

        [Test]
        public async Task Highlight_WhenSearchingText_MarksTheMatchesAndEscapesTheRest()
        {
            var tag = Guid.NewGuid().ToString("N");
            var bike = new Product { Tag = tag, Name = "Bike", Description = "A fast red bike for <b>city</b> streets." };
            var bell = new Product { Tag = tag, Name = "Bell", Description = "A loud blue bell." };
            await SolrServer.Products.AddRangeAsync(new[] { bike, bell }, SolrCommit.Soft);

            var response = await SolrServer.Products
                .Search(product => product.Tag == tag && product.Description == "red")
                .Highlight(product => product.Description)
                .ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.Response.Docs.Select(product => product.Name), Is.EqualTo(new[] { "Bike" }));
                Assert.That(response.GetSnippets(bike.Id, product => product.Description), Is.EqualTo(new[] { "A fast <em>red</em> bike for &lt;b&gt;city&lt;&#x2F;b&gt; streets." }));
                Assert.That(response.GetSnippets(bell.Id, product => product.Description), Is.Empty);
            });
        }

        [Test]
        public async Task Highlight_WithMoreSnippetsAndMatchesFarApart_ReturnsOneSnippetPerMatch()
        {
            var tag = Guid.NewGuid().ToString("N");
            var filler = string.Concat(Enumerable.Repeat("The seat is black and comfortable on long rides. ", 6));
            var product = new Product { Tag = tag, Description = $"The frame is red. {filler}The bell is red too." };
            await SolrServer.Products.AddAsync(product, SolrCommit.Soft);

            var oneSnippet = await SolrServer.Products.Search(item => item.Tag == tag && item.Description == "red").Highlight(item => item.Description).ToResponseAsync();
            var twoSnippets = await SolrServer.Products.Search(item => item.Tag == tag && item.Description == "red").Highlight(item => item.Description, snippets: 2).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(oneSnippet.GetSnippets(product.Id, item => item.Description), Has.Count.EqualTo(1));
                Assert.That(twoSnippets.GetSnippets(product.Id, item => item.Description), Has.Count.EqualTo(2));
            });
        }

        [Test]
        public async Task Where_WithTwoWordsOnATextProperty_FindsProductsWithEitherWord()
        {
            var tag = Guid.NewGuid().ToString("N");
            var products = new[]
            {
                new Product { Tag = tag, Name = "Both", Description = "A red bike" },
                new Product { Tag = tag, Name = "Red", Description = "A red bell" },
                new Product { Tag = tag, Name = "Bike", Description = "A blue bike" },
                new Product { Tag = tag, Name = "Neither", Description = "A blue bell" }
            };
            await SolrServer.Products.AddRangeAsync(products, SolrCommit.Soft);

            var eitherWord = await SolrServer.Products.Where(product => product.Tag == tag && product.Description == "red bike").ToListAsync();
            var bothWords = await SolrServer.Products.Where(product => product.Tag == tag && product.Description == "red" && product.Description == "bike").ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(eitherWord.Select(product => product.Name), Is.EquivalentTo(new[] { "Both", "Red", "Bike" }));
                Assert.That(bothWords.Select(product => product.Name), Is.EqualTo(new[] { "Both" }));
            });
        }

        [Test]
        public async Task GroupBy_WhenCalled_ReturnsTheSameGroupsAsCSharpInSortOrder()
        {
            var expected = _catalog
                .GroupBy(product => product.Price)
                .OrderBy(group => group.Key.HasValue)
                .ThenBy(group => group.Key)
                .Select(group => new { Value = group.Key?.ToString("0.0###", CultureInfo.InvariantCulture), Count = group.Count() })
                .ToList();

            var groups = await Catalog().OrderBy(product => product.Price).GroupBy(product => product.Price, perGroup: 1).Take(100).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(groups.Select(group => group.Value), Is.EqualTo(expected.Select(group => group.Value)));
                Assert.That(groups.Select(group => group.DocList.NumFound), Is.EqualTo(expected.Select(group => (long)group.Count)));
                Assert.That(groups.Select(group => group.DocList.Docs.Count), Is.All.EqualTo(1));
            });
        }

        [Test]
        public async Task GroupBy_WithPerGroupAndTake_LimitsDocumentsAndGroups()
        {
            var groups = await Catalog().Where(product => product.Price != null).OrderBy(product => product.Name).GroupBy(product => product.Price, perGroup: 2).Take(2).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(groups, Has.Count.EqualTo(2));
                Assert.That(groups.SelectMany(group => group.DocList.Docs).Select(product => product.Id), Is.Unique);
                // On SolrCloud, Basket and Chain are often on different shards, and Chain's shard may rank two other prices first.
                Assert.That(groups.Single(group => group.Value == "20.0").DocList.Docs.Select(product => product.Name), Is.EqualTo(new[] { "Basket", "Chain" }));
                Assert.That(groups.Single(group => group.Value == "20.0").DocList.NumFound, Is.EqualTo(2));
            });
        }

        [Test]
        public async Task GroupBy_CountAsync_CountsTheGroups()
        {
            var expected = _catalog.Select(product => product.Price).Distinct().Count();

            var count = await Catalog().GroupBy(product => product.Price).CountAsync();

            Assert.That(count, SolrServer.IsSolrCloud ? Is.InRange(expected, _catalog.Count) : Is.EqualTo(expected));
        }

        [TestCaseSource(nameof(ChildPredicates))]
        public async Task Where_WithAnyOrAllOnParts_ReturnsWhatTheSameCSharpReturns(Expression<Func<Product, bool>> predicate)
        {
            var tag = await AddProductsWithPartsAsync();
            var expected = _productsWithParts.Where(predicate.Compile()).Select(product => product.Name).ToList();

            var products = await SolrServer.Products.Where(product => product.Tag == tag).Where(predicate).Take(100).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(expected, Is.Not.Empty.And.Count.LessThan(_productsWithParts.Count), "Each case should match some products but not all, or it proves nothing.");
                Assert.That(products.Select(product => product.Name), Is.EquivalentTo(expected));
            });
        }

        private static IEnumerable<TestCaseData> ChildPredicates()
        {
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Price > 100), "any part over 100");
            yield return Case(product => product.Parts != null && product.Parts.Any(), "any part at all");
            yield return Case(product => product.Parts == null || !product.Parts.Any(part => part.Price > 100), "no part over 100");
            yield return Case(product => product.Parts == null || product.Parts.All(part => part.Price < 100), "every part under 100");
            yield return Case(product => product.Quantity > 1 && product.Parts != null && product.Parts.Any(part => part.Name == "O'Brien bell"), "next to another condition, with a quote");
            yield return Case(product => product.Name == "Plain" || (product.Parts != null && product.Parts.Any(part => part.Name!.StartsWith("Fr"))), "inside an or");
        }

        [Test]
        public async Task Select_WithSomeFields_ReturnsTheSameAsSelectingInCSharp()
        {
            var expected = _catalog.Where(product => product.Price > 20).Select(product => new { product.Name, Double = product.Price * 2 }).ToList();

            var selected = await Catalog().Where(product => product.Price > 20).Select(product => new { product.Name, Double = product.Price * 2 }).ToListAsync();

            Assert.That(selected, Is.EquivalentTo(expected));
        }

        [Test]
        public async Task Select_WithSomeFields_LeavesTheOtherFieldsOut()
        {
            var selected = await Catalog().Where(product => product.Name == "Bike").Select(product => product).ToListAsync();
            var narrowed = await Catalog().Where(product => product.Name == "Bike").Select(product => new Product { Name = product.Name, Tags = product.Tags }).ToListAsync();
            var fromSolr = await SolrServer.Products.GetAsync(Catalog().Where(product => product.Name == "Bike").Select(product => product.Name).ToQueryBuilder());

            Assert.Multiple(() =>
            {
                Assert.That(selected.Single().Price, Is.EqualTo(100));
                Assert.That(narrowed.Single().Tags, Is.EqualTo(new[] { "red", "sport" }));
                Assert.That(fromSolr.Response.Docs.Single().Name, Is.EqualTo("Bike"));
                Assert.That(fromSolr.Response.Docs.Single().Price, Is.Null);
            });
        }

        [Test]
        public async Task ToScoredListAsync_WhenSearching_ReturnsTheBestMatchFirstWithItsScore()
        {
            var results = await SolrServer.Products.Search(product => product.Tag == _catalogTag && (product.Name == "Bike" || product.Tags!.Contains("red"))).ToScoredListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(results.First().Document.Name, Is.EqualTo("Bike"));
                Assert.That(results.Select(result => result.Score), Is.Ordered.Descending);
                Assert.That(results.Select(result => result.Score), Is.All.GreaterThan(0));
            });
        }

        private async Task<string> AddProductsWithPartsAsync()
        {
            if (_productsWithPartsTag != null)
            {
                return _productsWithPartsTag;
            }

            var tag = Guid.NewGuid().ToString("N");
            _productsWithParts = new List<Product>
            {
                new Product { Tag = tag, Name = "Expensive", Quantity = 2, Parts = new List<Part> { new Part { Name = "Frame", Price = 500 }, new Part { Name = "O'Brien bell", Price = 5 } } },
                new Product { Tag = tag, Name = "Cheap", Quantity = 2, Parts = new List<Part> { new Part { Name = "Seat", Price = 50 } } },
                new Product { Tag = tag, Name = "Single", Quantity = 1, Parts = new List<Part> { new Part { Name = "O'Brien bell", Price = 5 } } },
                new Product { Tag = tag, Name = "Plain", Quantity = 2 }
            };
            await SolrServer.Products.AddRangeAsync(_productsWithParts, SolrCommit.Hard);
            _productsWithPartsTag = tag;
            return tag;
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

        private static async Task<List<string>> ReadIdsAsync(IAsyncEnumerable<Product> products)
        {
            var ids = new List<string>();
            await foreach (var product in products)
            {
                ids.Add(product.Id);
            }

            return ids;
        }

        private static TestCaseData Case(Expression<Func<Product, bool>> predicate, string name)
        {
            return new TestCaseData(predicate).SetArgDisplayNames(name);
        }
    }
}
