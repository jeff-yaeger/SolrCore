namespace SolrCoreIntegrationTests
{
    using System.Globalization;
    using System.Linq.Expressions;
    using Models;
    using SolrCore;
    using SolrCore.Facets;
    using SolrCore.Linq;

    // Every case runs the same lambda in Solr and in plain C#, so the C# result is the expected one.
    public class LinqEdgeCaseTests
    {
        private const string Backslash = @"C:\bolt";
        private const string Quoted = "\"quoted\"";
        private const string Braces = "{braces}";
        private const string Wildcards = "*star?";
        private const string Punctuation = "a:b (c) [d] && e || !f";
        private const string Accented = "Café";
        private const string Apostrophe = "O'Brien's";
        private const string FacetNameWithSymbols = "under $10 & \"cheap\"";
        private const string OddName = @"Odd \ ""name"" O'Brien: *? (x) [y] {z}";
        private const string TagWithSpace = "red blue";

        private static readonly string[] Names = { "Seat", Accented };
        private static readonly DateTime January = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private List<Product> _products = new();

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            _products = new List<Product>
            {
                NewProduct("Alpha", price: 10, quantity: 1, days: 0, new[] { "red" }, Part(Backslash, 5), Part(Quoted, 15)),
                NewProduct("Beta", price: 20, quantity: 2, days: 10, new[] { "red", "sport" }, Part(Braces, null), Part("Frame", 200)),
                NewProduct("Gamma", price: 20, quantity: null, days: 20, new[] { "sport" }, Part(Wildcards, 15)),
                NewProduct("Delta", price: null, quantity: 3, days: 40, Array.Empty<string>(), Part(Punctuation, 50), Part(Accented, 5)),
                NewProduct("Epsilon", price: 30, quantity: 0, days: 45, new[] { "red" }),
                NewProduct("Eta", price: 7, quantity: 1, days: 70, new[] { "blue" }, Part(null, 7), Part(Apostrophe, 70)),
                NewProduct("Theta", price: 1000, quantity: 2, days: 80, new[] { "sport", "blue" }, Part("Frame", 200), Part("Seat", 50)),
                NewProduct("Iota", price: 5, quantity: 2, days: 100, new[] { "red" }, Part("Seat", 500), Part("Bell", 5)),
                NewProduct(OddName, price: 0, quantity: -3, days: 30, new[] { TagWithSpace })
            };
            await SolrServer.Products.AddRangeAsync(_products, SolrCommit.Hard);
        }

        [TestCaseSource(nameof(Predicates))]
        public async Task Where_WithAnUnusualCondition_ReturnsWhatTheSameCSharpReturns(Expression<Func<Product, bool>> predicate)
        {
            var expected = Expected(predicate);

            var products = await Tagged().Where(predicate).Take(100).ToListAsync();
            var searched = await Tagged().Search(predicate).Take(100).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(expected, Is.Not.Empty.And.Count.LessThan(_products.Count), "Each case should match some products but not all, or it proves nothing.");
                Assert.That(products.Select(product => product.Name), Is.EquivalentTo(expected));
                Assert.That(searched.Select(product => product.Name), Is.EquivalentTo(expected));
            });
        }

        private static IEnumerable<TestCaseData> Predicates()
        {
            var filter = new { Name = "Alpha", Prefix = @"Odd \ ""na" };
            var namesWithOdd = new[] { OddName, "Alpha", null };
            yield return Case(product => product.Name == OddName, "a name full of query syntax");
            yield return Case(product => product.Name != OddName, "not a name full of query syntax");
            yield return Case(product => product.Name!.StartsWith(@"Odd \"), "a prefix ending in a backslash");
            yield return Case(product => product.Name!.StartsWith(filter.Prefix), "a prefix with a backslash and a quote");
            yield return Case(product => product.Name == filter.Name, "a property of a captured object");
            yield return Case(product => namesWithOdd.Contains(product.Name), "one of several names, one of them odd");
            yield return Case(product => product.Tags != null && product.Tags.Contains(TagWithSpace), "a list value with a space");
            yield return Case(product => product.Tags != null && product.Tags.Contains("red"), "a list value that is part of another");
            yield return Case(product => product.Price == 0, "zero");
            yield return Case(product => product.Quantity < 0, "a negative number");
            yield return Case(product => product.Quantity > 1L, "a long compared with an int field");
            yield return Case(product => product.Quantity != null && product.Quantity.Value >= 2, "Value on a nullable field");
            yield return Case(product => product.CreatedDate < January.AddDays(15), "a date worked out by a method");
            yield return Case(product => product.CreatedDate == January.AddDays(30), "an exact date");
            yield return Case(product => !(product.Quantity >= 0) && product.Quantity != null, "negated and not missing");
        }

        [TestCaseSource(nameof(ChildPredicates))]
        public async Task Where_WithAnyOrAll_ReturnsWhatTheSameCSharpReturns(Expression<Func<Product, bool>> predicate)
        {
            var expected = Expected(predicate);

            var products = await Tagged().Where(predicate).Take(100).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(expected, Is.Not.Empty.And.Count.LessThan(_products.Count), "Each case should match some products but not all, or it proves nothing.");
                Assert.That(products.Select(product => product.Name), Is.EquivalentTo(expected));
            });
        }

        private static IEnumerable<TestCaseData> ChildPredicates()
        {
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name == Backslash), "a backslash");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name == Quoted), "double quotes");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name == Braces), "braces");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name == Wildcards), "wildcard characters");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name == Punctuation), "query syntax characters");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name == Accented), "an accent");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name == Apostrophe), "an apostrophe");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name != null && part.Name.StartsWith(@"C:\")), "a prefix ending in a backslash");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name != null && part.Name.StartsWith("O'B")), "a prefix with an apostrophe");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Price == null), "a part without a price");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name == null), "a part without a name");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => !(part.Price > 10)), "not over 10, including a missing price");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Price != null && part.Price < 10), "a price under 10");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Price >= 15 && part.Price <= 50), "a price range");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Price > 100 || part.Name == Accented), "an or inside Any");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => Names.Contains(part.Name)), "one of several names");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name == "Seat" && part.Price < 100), "both on the same part");
            yield return Case(product => product.Parts != null && product.Parts.Any(part => part.Name == "Seat") && product.Parts.Any(part => part.Price < 100), "each on any part");
            yield return Case(product => product.Parts == null || product.Parts.All(part => part.Price != null), "every part has a price");
            yield return Case(product => product.Parts == null || product.Parts.All(part => part.Price > 10), "every part over 10");
            yield return Case(product => product.Parts != null && !product.Parts.All(part => part.Price > 10), "not every part over 10");
            yield return Case(product => product.Parts != null && product.Parts.All(part => part.Price > 10) && product.Parts.Any(), "has parts and all over 10");
            yield return Case(product => !(product.Parts != null && (product.Parts.Any(part => part.Name == "Frame") || product.Parts.Any(part => part.Price < 10))), "not either of two");
            yield return Case(product => product.Price > 15 && product.Parts != null && product.Parts.Any(part => part.Price > 100), "with a condition on the product");
            yield return Case(product => product.Tags != null && product.Tags.Contains("red") && product.Parts != null && product.Parts.Any(), "with a list field");
            yield return Case(product => product.Name == "Epsilon" || (product.Parts != null && product.Parts.Any(part => part.Name == Backslash)) || product.Quantity == null, "in an or of three");
        }

        [Test]
        public async Task Where_WithAnyAndAVariable_UsesTheValueAtTheTimeOfTheQuery()
        {
            var minimumPrice = 100.0;
            Expression<Func<Product, bool>> predicate = product => product.Parts != null && product.Parts.Any(part => part.Price >= minimumPrice);
            var before = await Tagged().Where(predicate).ToListAsync();
            minimumPrice = 400;
            var after = await Tagged().Where(predicate).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(before.Select(product => product.Name), Is.EquivalentTo(new[] { "Beta", "Theta", "Iota" }));
                Assert.That(after.Select(product => product.Name), Is.EquivalentTo(new[] { "Iota" }));
            });
        }

        [Test]
        public async Task AddRangeAsync_WithAnEmptyListOfParts_SavesAProductWithoutParts()
        {
            var tag = Guid.NewGuid().ToString("N");
            var empty = new Product { Tag = tag, Name = "Empty", Parts = new List<Part>() };
            await SolrServer.Products.AddRangeAsync(new[] { empty }, SolrCommit.Hard);

            var withoutParts = await SolrServer.Products.Where(product => product.Tag == tag && product.Parts == null).CountAsync();
            var withParts = await SolrServer.Products.Where(product => product.Tag == tag && product.Parts != null).CountAsync();

            Assert.Multiple(() =>
            {
                Assert.That(withoutParts, Is.EqualTo(1));
                Assert.That(withParts, Is.Zero);
            });
        }

        [Test]
        public async Task Search_WithAny_FindsTheSameAsWhere()
        {
            Expression<Func<Product, bool>> predicate = product => product.Parts != null && product.Parts.Any(part => part.Name == Quoted || part.Name == Backslash);

            var products = await SolrServer.Products.Where(product => product.Tag == _tag).Search(predicate).ToListAsync();

            Assert.That(products.Select(product => product.Name), Is.EquivalentTo(Expected(predicate)));
        }

        [Test]
        public async Task CountAndPaging_WithAny_AgreeWithCSharp()
        {
            Expression<Func<Product, bool>> predicate = product => product.Parts != null && product.Parts.Any(part => part.Price > 10);
            var expected = _products.AsQueryable().Where(predicate).OrderBy(product => product.Id, StringComparer.Ordinal).Select(product => product.Name).ToList();

            var count = await Tagged().Where(predicate).CountAsync();
            var paged = await ReadAllAsync(Tagged().Where(predicate).OrderBy(product => product.Id).AsAsyncEnumerable(pageSize: 1));
            var groups = await Tagged().Where(predicate).GroupBy(product => product.Quantity).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(count, Is.EqualTo(expected.Count));
                Assert.That(paged.Select(product => product.Name), Is.EqualTo(expected));
                Assert.That(groups, Has.Count.EqualTo(_products.AsQueryable().Where(predicate).Select(product => product.Quantity).Distinct().Count()));
                Assert.That(groups.Sum(group => group.DocList.NumFound), Is.EqualTo(expected.Count));
            });
        }

        [Test]
        public async Task FacetByQuery_WithAnyOnHardNames_CountsLikeCSharp()
        {
            Expression<Func<Product, bool>> backslashOrQuote = product => product.Parts != null && product.Parts.Any(part => part.Name == Backslash || part.Name == Quoted || part.Name == Apostrophe);
            Expression<Func<Product, bool>> allPriced = product => product.Parts == null || product.Parts.All(part => part.Price != null);

            var response = await Tagged()
                .FacetByQuery("hard", backslashOrQuote)
                .FacetByQuery("allPriced", allPriced)
                .FacetByQuery(FacetNameWithSymbols, product => product.Price < 10)
                .Take(0)
                .ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.Facets.GetCount("hard"), Is.EqualTo(Expected(backslashOrQuote).Count));
                Assert.That(response.Facets.GetCount("allPriced"), Is.EqualTo(Expected(allPriced).Count));
                Assert.That(response.Facets.GetCount(FacetNameWithSymbols), Is.EqualTo(_products.Count(product => product.Price < 10)));
            });
        }

        [Test]
        public async Task FacetBy_WithATaggedAnyFilterLeftOut_CountsAsIfTheFilterWasNotThere()
        {
            var response = await Tagged()
                .Where(product => product.Parts != null && product.Parts.Any(part => part.Name == "Frame"), tag: "parts")
                .FacetBy(product => product.Tags, excludeTag: "parts", subFacets: tag => tag.FacetBy(product => product.Quantity))
                .FacetBy(product => product.Quantity)
                .ToResponseAsync();

            var withFrame = _products.Where(product => product.Parts != null && product.Parts.Any(part => part.Name == "Frame")).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(response.Response.Docs.Select(product => product.Name), Is.EquivalentTo(withFrame.Select(product => product.Name)));
                Assert.That(ValuesAndCounts(response.GetBuckets(product => product.Tags)), Is.EquivalentTo(ValuesAndCounts(CountTags(_products))));
                Assert.That(response.GetBuckets(product => product.Quantity), Is.EquivalentTo(CountQuantities(withFrame)));
                foreach (var bucket in response.GetBuckets(product => product.Tags))
                {
                    Assert.That(bucket.Facets.GetBuckets(nameof(Product.Quantity)), Is.EquivalentTo(CountQuantities(WithTag(_products, bucket.Value))), bucket.Value);
                }
            });
        }

        [Test]
        public async Task FacetByQuery_WithSubFacets_CountsInsideTheQueryLikeCSharp()
        {
            var response = await Tagged()
                .FacetByQuery("cheap", product => product.Price < 25, subFacets: cheap => cheap
                    .FacetBy(product => product.Tags)
                    .FacetByQuery("withParts", product => product.Parts != null && product.Parts.Any()))
                .Take(0)
                .ToResponseAsync();

            var cheap = _products.Where(product => product.Price < 25).ToList();
            var cheapResults = response.Facets.GetFacets("cheap");
            Assert.Multiple(() =>
            {
                Assert.That(cheapResults.Count, Is.EqualTo(cheap.Count));
                Assert.That(response.Facets.GetCount("cheap"), Is.EqualTo(cheap.Count));
                Assert.That(cheapResults.GetBuckets(nameof(Product.Tags)), Is.EquivalentTo(CountTags(cheap)));
                Assert.That(cheapResults.GetCount("withParts"), Is.EqualTo(cheap.Count(product => product.Parts != null && product.Parts.Any())));
            });
        }

        [Test]
        public async Task FacetBy_ThreeLevelsDeep_CountsLikeCSharp()
        {
            var response = await Tagged()
                .FacetBy(product => product.Tags, subFacets: tag => tag
                    .FacetBy(product => product.Tags, subFacets: otherTag => otherTag
                        .FacetByRange(product => product.Price, 0, 40, 20)))
                .Take(0)
                .ToResponseAsync();

            Assert.Multiple(() =>
            {
                foreach (var tag in response.GetBuckets(product => product.Tags))
                {
                    var tagged = WithTag(_products, tag.Value);
                    Assert.That(ValuesAndCounts(tag.Facets.GetBuckets(nameof(Product.Tags))), Is.EquivalentTo(ValuesAndCounts(CountTags(tagged))), tag.Value);
                    foreach (var otherTag in tag.Facets.GetBuckets(nameof(Product.Tags)))
                    {
                        var both = WithTag(tagged, otherTag.Value);
                        var expectedRanges = new[] { 0.0, 20.0 }.Select(start => new FacetBucket(start.ToString("0.0", CultureInfo.InvariantCulture), both.Count(product => product.Price >= start && product.Price < start + 20)));
                        Assert.That(otherTag.Facets.GetBuckets(nameof(Product.Price)), Is.EqualTo(expectedRanges), $"{tag.Value} and {otherTag.Value}");
                    }
                }
            });
        }

        [Test]
        public async Task FacetByRange_WithDatesAndSubFacets_CountsEachMonthLikeCSharp()
        {
            var months = Enumerable.Range(0, 4).Select(month => January.AddMonths(month)).ToList();

            var response = await Tagged()
                .FacetByRange(product => product.CreatedDate, January, January.AddMonths(4), "+1MONTH", subFacets: month => month.FacetBy(product => product.Tags, limit: 1))
                .Take(0)
                .ToResponseAsync();

            var buckets = response.GetBuckets(product => product.CreatedDate);
            Assert.Multiple(() =>
            {
                Assert.That(buckets.Select(bucket => bucket.Value), Is.EqualTo(months.Select(month => month.ToSolrValue())));
                foreach (var (bucket, month) in buckets.Zip(months))
                {
                    var inMonth = _products.Where(product => product.CreatedDate >= month && product.CreatedDate < month.AddMonths(1)).ToList();
                    Assert.That(bucket.Count, Is.EqualTo(inMonth.Count), bucket.Value);
                    var topTag = bucket.Facets.GetBuckets(nameof(Product.Tags));
                    Assert.That(topTag, Has.Count.EqualTo(inMonth.Any(product => product.Tags != null) ? 1 : 0), bucket.Value);
                    Assert.That(topTag.Select(tag => tag.Count), Is.EqualTo(CountTags(inMonth).Take(1).Select(tag => tag.Count)), bucket.Value);
                }
            });
        }

        [Test]
        public async Task FacetBy_WhenNothingMatches_ReturnsEmptyResultsInsteadOfThrowing()
        {
            var response = await Tagged()
                .Where(product => product.Name == "No such product")
                .FacetBy(product => product.Tags, subFacets: tag => tag.FacetBy(product => product.Quantity))
                .FacetByQuery("cheap", product => product.Price < 10, subFacets: cheap => cheap.FacetBy(product => product.Tags))
                .ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.Facets.Count, Is.Zero);
                Assert.That(response.GetBuckets(product => product.Tags), Is.Empty);
                Assert.That(response.Facets.GetCount("cheap"), Is.Zero);
                Assert.That(response.Facets.GetFacets("cheap").GetBuckets(nameof(Product.Tags)), Is.Empty);
            });
        }

        [Test]
        public async Task FacetBy_OnANumberWithAllValues_ReturnsEveryValueAsSolrWritesIt()
        {
            var response = await Tagged().FacetBy(product => product.Quantity, TermsFacet.AllValues).Take(0).ToResponseAsync();

            Assert.That(response.GetBuckets(product => product.Quantity), Is.EquivalentTo(CountQuantities(_products)));
        }

        [Test]
        public async Task Select_WithNestedParts_ReturnsTheSameAsReadingWholeProducts()
        {
            var wholeProducts = await Tagged().OrderBy(product => product.Name).ToListAsync();

            var selected = await Tagged().OrderBy(product => product.Name).Select(product => new { product.Name, product.Parts }).ToListAsync();

            Assert.That(selected, Is.EqualTo(wholeProducts.Select(product => new { product.Name, product.Parts })));
        }

        [Test]
        public async Task Select_InEdgeCases_ReturnsWhatCSharpReturns()
        {
            var markup = 1.5;
            var expectedOrder = _products.OrderBy(product => product.Price).ThenBy(product => product.Id, StringComparer.Ordinal).Select(product => product.Name).ToList();
            var expectedDescending = _products.OrderByDescending(product => product.Price).ThenBy(product => product.Id, StringComparer.Ordinal).Select(product => product.Name).ToList();

            var none = await Tagged().Select(product => product.Name).Take(0).ToListAsync();
            var pastTheEnd = await Tagged().Select(product => product.Name).Skip(100).ToListAsync();
            var noMatch = await Tagged().Where(product => product.Name == "No such product").Select(product => product.Price).FirstOrDefaultAsync();
            var constants = await Tagged().Select(product => 1).Take(100).ToListAsync();
            var withVariable = await Tagged().Where(product => product.Name == "Alpha").Select(product => product.Price * markup).FirstOrDefaultAsync();
            var lists = await Tagged().Where(product => product.Name == "Beta").Select(product => product.Tags).FirstOrDefaultAsync();
            var dates = await Tagged().Where(product => product.Name == "Gamma").Select(product => product.CreatedDate).FirstOrDefaultAsync();
            var ordered = await Tagged().OrderBy(product => product.Price).ThenBy(product => product.Id).Select(product => product.Name).ToListAsync();
            var descending = await Tagged().OrderByDescending(product => product.Price).ThenBy(product => product.Id).Select(product => product.Name).ToListAsync();
            var paged = await ReadAllAsync(Tagged().OrderBy(product => product.Price).Select(product => product.Name!.ToUpperInvariant()).AsAsyncEnumerable(pageSize: 1));

            Assert.Multiple(() =>
            {
                Assert.That(none, Is.Empty);
                Assert.That(pastTheEnd, Is.Empty);
                Assert.That(noMatch, Is.Null);
                Assert.That(constants, Has.Count.EqualTo(_products.Count));
                Assert.That(withVariable, Is.EqualTo(15));
                Assert.That(lists, Is.EqualTo(new[] { "red", "sport" }));
                Assert.That(dates, Is.EqualTo(January.AddDays(20)));
                Assert.That(dates.Kind, Is.EqualTo(DateTimeKind.Utc));
                Assert.That(ordered, Is.EqualTo(expectedOrder));
                Assert.That(descending, Is.EqualTo(expectedDescending));
                Assert.That(paged, Is.EqualTo(_products.OrderBy(product => product.Price).ThenBy(product => product.Id, StringComparer.Ordinal).Select(product => product.Name!.ToUpperInvariant())));
            });
        }

        [Test]
        public async Task OrderBy_WithMissingNegativeAndZeroValues_SortsLikeCSharp()
        {
            var tag = Guid.NewGuid().ToString("N");
            var products = new List<Product>
            {
                new Product { Tag = tag, Name = "b", Price = -1, Quantity = 0 },
                new Product { Tag = tag, Name = null, Price = null, Quantity = null },
                new Product { Tag = tag, Name = "a", Price = 0, Quantity = -5 },
                new Product { Tag = tag, Name = "c", Price = 5, Quantity = null },
                new Product { Tag = tag, Name = null, Price = 0.5, Quantity = 2 }
            };
            await SolrServer.Products.AddRangeAsync(products, SolrCommit.Hard);
            var query = SolrServer.Products.Where(product => product.Tag == tag);

            var byPrice = await query.OrderBy(product => product.Price).ToListAsync();
            var byPriceDescending = await query.OrderByDescending(product => product.Price).ToListAsync();
            var byQuantityThenName = await query.OrderBy(product => product.Quantity).ThenByDescending(product => product.Name).ThenBy(product => product.Price).ToListAsync();
            var byNamePaged = await ReadAllAsync(query.OrderBy(product => product.Name).ThenBy(product => product.Price).AsAsyncEnumerable(pageSize: 1));
            var groupsByQuantity = await query.OrderBy(product => product.Quantity).GroupBy(product => product.Quantity).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(byPrice.Select(product => product.Price), Is.EqualTo(products.Select(product => product.Price).OrderBy(price => price)));
                Assert.That(byPriceDescending.Select(product => product.Price), Is.EqualTo(products.Select(product => product.Price).OrderByDescending(price => price)));
                Assert.That(byQuantityThenName.Select(product => product.Price), Is.EqualTo(products.OrderBy(product => product.Quantity).ThenByDescending(product => product.Name, StringComparer.Ordinal).ThenBy(product => product.Price).Select(product => product.Price)));
                Assert.That(byNamePaged.Select(product => product.Price), Is.EqualTo(products.OrderBy(product => product.Name, StringComparer.Ordinal).ThenBy(product => product.Price).Select(product => product.Price)));
                Assert.That(groupsByQuantity.Select(group => group.Value), Is.EqualTo(new[] { null, "-5", "0", "2" }));
            });
        }

        [Test]
        public async Task GroupBy_InEdgeCases_ReturnsWhatCSharpReturns()
        {
            var byMissingField = await Tagged().Where(product => product.Price == null).GroupBy(product => product.Price, perGroup: 100).ToListAsync();
            var none = await Tagged().GroupBy(product => product.Quantity).Take(0).ToListAsync();
            var pastTheEnd = await Tagged().GroupBy(product => product.Quantity).Skip(100).ToListAsync();
            var noMatch = await Tagged().Where(product => product.Name == "No such product").GroupBy(product => product.Quantity).ToListAsync();
            var noMatchCount = await Tagged().Where(product => product.Name == "No such product").GroupBy(product => product.Quantity).CountAsync();
            var morePerGroupThanThere = await Tagged().OrderBy(product => product.Quantity).GroupBy(product => product.Quantity, perGroup: 100).Take(100).ToListAsync();
            var expected = _products.GroupBy(product => product.Quantity).OrderBy(group => group.Key).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(byMissingField.Single().Value, Is.Null);
                Assert.That(byMissingField.Single().DocList.Docs.Select(product => product.Name), Is.EqualTo(_products.Where(product => product.Price == null).Select(product => product.Name)));
                Assert.That(none, Is.Empty);
                Assert.That(pastTheEnd, Is.Empty);
                Assert.That(noMatch, Is.Empty);
                Assert.That(noMatchCount, Is.Zero);
                Assert.That(morePerGroupThanThere.Select(group => group.Value), Is.EqualTo(expected.Select(group => group.Key?.ToString(CultureInfo.InvariantCulture))));
                Assert.That(morePerGroupThanThere.Select(group => group.DocList.Docs.Count), Is.EqualTo(expected.Select(group => group.Count())));
            });
        }

        [Test]
        public async Task Highlight_InEdgeCases_ReturnsNoSnippetsInsteadOfThrowing()
        {
            var tag = Guid.NewGuid().ToString("N");
            var quoted = new Product { Tag = tag, Name = "Quoted", Description = "Say \"red\" & mean <red>, O'Brien's red." };
            var plain = new Product { Tag = tag, Name = "Plain", Description = "Nothing to see." };
            var empty = new Product { Tag = tag, Name = "Empty" };
            await SolrServer.Products.AddRangeAsync(new[] { quoted, plain, empty }, SolrCommit.Hard);

            var filteredOnly = await SolrServer.Products.Where(product => product.Tag == tag).Highlight(product => product.Description).ToResponseAsync();
            var searched = await SolrServer.Products.Search(product => product.Tag == tag && product.Description == "red").Highlight(product => product.Description, snippets: 3).ToResponseAsync();
            var noMatch = await SolrServer.Products.Search(product => product.Tag == tag && product.Description == "green").Highlight(product => product.Description).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(filteredOnly.Response.Docs, Has.Count.EqualTo(3));
                Assert.That(filteredOnly.GetSnippets(quoted.Id, product => product.Description), Is.Empty);
                Assert.That(searched.GetSnippets(quoted.Id, product => product.Description), Is.EqualTo(new[] { "Say &quot;<em>red</em>&quot; &amp; mean &lt;<em>red</em>&gt;, O&#x27;Brien&#x27;s <em>red</em>." }));
                Assert.That(searched.GetSnippets(empty.Id, product => product.Description), Is.Empty);
                Assert.That(searched.GetSnippets("no such id", product => product.Description), Is.Empty);
                Assert.That(searched.GetSnippets(quoted.Id, product => product.Name), Is.Empty);
                Assert.That(noMatch.Response.Docs, Is.Empty);
                Assert.That(noMatch.GetSnippets(quoted.Id, product => product.Description), Is.Empty);
            });
        }

        [Test]
        public async Task AsAsyncEnumerable_InEdgeCases_ReadsEachProductOnce()
        {
            var tiesByPage = await ReadAllAsync(Tagged().OrderBy(product => product.Quantity).AsAsyncEnumerable(pageSize: 1));
            var limited = await ReadAllAsync(Tagged().Take(3).AsAsyncEnumerable(pageSize: 2));
            var exactPages = await ReadAllAsync(Tagged().Take(4).AsAsyncEnumerable(pageSize: 2));
            var nothing = await ReadAllAsync(Tagged().Take(0).AsAsyncEnumerable(pageSize: 2));
            var biggerThanAll = await ReadAllAsync(Tagged().AsAsyncEnumerable(pageSize: 1000));

            Assert.Multiple(() =>
            {
                Assert.That(tiesByPage.Select(product => product.Name), Is.EqualTo(_products.OrderBy(product => product.Quantity).ThenBy(product => product.Id, StringComparer.Ordinal).Select(product => product.Name)));
                Assert.That(limited, Has.Count.EqualTo(3));
                Assert.That(limited.Select(product => product.Id), Is.Unique);
                Assert.That(exactPages, Has.Count.EqualTo(4));
                Assert.That(nothing, Is.Empty);
                Assert.That(biggerThanAll.Select(product => product.Name), Is.EquivalentTo(_products.Select(product => product.Name)));
                Assert.Throws<ArgumentOutOfRangeException>(() => Tagged().AsAsyncEnumerable(pageSize: 0));
                Assert.Throws<InvalidOperationException>(() => Tagged().Skip(1).AsAsyncEnumerable());
            });
        }

        [Test]
        public async Task ToScoredListAsync_InEdgeCases_ReturnsEveryDocumentWithAScore()
        {
            var filteredOnly = await Tagged().Take(100).ToScoredListAsync();
            var sortedByPrice = await Tagged().OrderBy(product => product.Price).ThenBy(product => product.Id).Take(100).ToScoredListAsync();
            var none = await Tagged().Take(0).ToScoredListAsync();
            var skipped = await Tagged().OrderBy(product => product.Id).Skip(6).ToScoredListAsync();
            var searched = await Tagged().Search(product => product.Parts != null && product.Parts.Any(part => part.Name == "Seat")).ToScoredListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(filteredOnly, Has.Count.EqualTo(_products.Count));
                Assert.That(filteredOnly.Select(result => result.Score), Is.All.EqualTo(1));
                Assert.That(sortedByPrice.Select(result => result.Document.Name), Is.EqualTo(_products.OrderBy(product => product.Price).ThenBy(product => product.Id, StringComparer.Ordinal).Select(product => product.Name)));
                Assert.That(none, Is.Empty);
                Assert.That(skipped.Select(result => result.Document.Name), Is.EqualTo(_products.OrderBy(product => product.Id, StringComparer.Ordinal).Skip(6).Select(product => product.Name)));
                Assert.That(searched.Select(result => result.Document.Name), Is.EquivalentTo(new[] { "Theta", "Iota" }));
            });
        }

        [Test]
        public async Task FacetStat_OnEachStatistic_WorksOutWhatCSharpWorksOut()
        {
            var prices = _products.Where(product => product.Price.HasValue).Select(product => product.Price!.Value).ToList();
            var quantities = _products.Where(product => product.Quantity.HasValue).Select(product => product.Quantity!.Value).ToList();

            var response = await Tagged()
                .FacetStat(product => product.Price, FacetStatistic.Minimum)
                .FacetStat(product => product.Price, FacetStatistic.Maximum)
                .FacetStat(product => product.Price, FacetStatistic.Average)
                .FacetStat(product => product.Price, FacetStatistic.Sum)
                .FacetStat(product => product.Quantity, FacetStatistic.Minimum)
                .FacetStat(product => product.Quantity, FacetStatistic.Sum)
                .FacetStat(product => product.Name, FacetStatistic.DistinctCount)
                .FacetStat(product => product.Tags, FacetStatistic.DistinctCount)
                .FacetStat(product => product.CreatedDate, FacetStatistic.Minimum, name: "firstCreated")
                .FacetStat(product => product.CreatedDate, FacetStatistic.Maximum, name: "lastCreated")
                .Take(0)
                .ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.Minimum), Is.EqualTo(prices.Min()));
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.Maximum), Is.EqualTo(prices.Max()));
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.Average), Is.EqualTo(prices.Average()).Within(0.000001));
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.Sum), Is.EqualTo(prices.Sum()).Within(0.000001));
                Assert.That(response.Facets.GetStat("MinimumQuantity"), Is.EqualTo(quantities.Min()));
                Assert.That(response.GetStat(product => product.Quantity, FacetStatistic.Sum), Is.EqualTo(quantities.Sum()));
                Assert.That(response.GetStat(product => product.Name, FacetStatistic.DistinctCount), Is.EqualTo(_products.Select(product => product.Name).Distinct().Count()));
                Assert.That(response.GetStat(product => product.Tags, FacetStatistic.DistinctCount), Is.EqualTo(_products.SelectMany(product => product.Tags ?? new List<string>()).Distinct().Count()));
                Assert.That(response.Facets.GetStatText("firstCreated"), Is.EqualTo(_products.Min(product => product.CreatedDate).ToSolrValue()));
                Assert.That(response.Facets.GetStatText("lastCreated"), Is.EqualTo(_products.Max(product => product.CreatedDate).ToSolrValue()));
                Assert.That(response.Facets.GetStat("lastCreated"), Is.Null);
            });
        }

        [Test]
        public async Task FacetStat_InsideBucketsAndQueryFacets_WorksOutEachGroupLikeCSharp()
        {
            var response = await Tagged()
                .FacetBy(product => product.Tags, subFacets: tag => tag
                    .FacetStat(product => product.Price, FacetStatistic.Average)
                    .FacetStat(product => product.Quantity, FacetStatistic.Maximum))
                .FacetByQuery("withParts", product => product.Parts != null && product.Parts.Any(), subFacets: withParts => withParts
                    .FacetStat(product => product.Price, FacetStatistic.Sum))
                .Take(0)
                .ToResponseAsync();

            var withParts = _products.Where(product => product.Parts != null && product.Parts.Any()).ToList();
            Assert.Multiple(() =>
            {
                foreach (var bucket in response.GetBuckets(product => product.Tags))
                {
                    var tagged = WithTag(_products, bucket.Value);
                    Assert.That(bucket.Facets.GetStat("AveragePrice"), Is.EqualTo(tagged.Average(product => product.Price)).Within(0.000001), bucket.Value);
                    Assert.That(bucket.Facets.GetStat("MaximumQuantity"), Is.EqualTo(tagged.Max(product => product.Quantity)), bucket.Value);
                }

                Assert.That(response.Facets.GetFacets("withParts").GetStat("SumPrice"), Is.EqualTo(withParts.Sum(product => product.Price)).Within(0.000001));
            });
        }

        [Test]
        public async Task FacetStat_WithATaggedFilterLeftOut_WorksOutTheStatAsIfTheFilterWasNotThere()
        {
            var response = await Tagged()
                .Where(product => product.Price > 15, tag: "price")
                .FacetStat(product => product.Price, FacetStatistic.Minimum, excludeTag: "price")
                .FacetStat(product => product.Price, FacetStatistic.Maximum, excludeTag: "price")
                .FacetStat(product => product.Price, FacetStatistic.Average)
                .Take(0)
                .ToResponseAsync();

            var filtered = _products.Where(product => product.Price > 15).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.Minimum), Is.EqualTo(_products.Min(product => product.Price)));
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.Maximum), Is.EqualTo(_products.Max(product => product.Price)));
                Assert.That(response.GetStat(product => product.Price, FacetStatistic.Average), Is.EqualTo(filtered.Average(product => product.Price)).Within(0.000001));
            });
        }

        [Test]
        public async Task FacetStat_WhenNoDocumentHasAValue_ReturnsNull()
        {
            var noMatch = await Tagged().Where(product => product.Name == "No such product").FacetStat(product => product.Price, FacetStatistic.Sum).Take(0).ToResponseAsync();
            var noValues = await Tagged().Where(product => product.Price == null).FacetStat(product => product.Price, FacetStatistic.Average).Take(0).ToResponseAsync();
            var byName = await Tagged().FacetBy(product => product.Name, subFacets: name => name.FacetStat(product => product.Price, FacetStatistic.Average)).Take(0).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(noMatch.GetStat(product => product.Price, FacetStatistic.Sum), Is.Null);
                Assert.That(noValues.Response.NumFound, Is.GreaterThan(0));
                Assert.That(noValues.GetStat(product => product.Price, FacetStatistic.Average), Is.Null);
                foreach (var bucket in byName.GetBuckets(product => product.Name))
                {
                    Assert.That(bucket.Facets.GetStat("AveragePrice"), Is.EqualTo(_products.Where(product => product.Name == bucket.Value).Average(product => product.Price)), bucket.Value);
                }
            });
        }

        private List<string?> Expected(Expression<Func<Product, bool>> predicate)
        {
            return _products.Where(predicate.Compile()).Select(product => product.Name).ToList();
        }

        private static List<FacetBucket> CountTags(IEnumerable<Product> products)
        {
            return products
                .SelectMany(product => product.Tags ?? new List<string>())
                .GroupBy(tag => tag)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new FacetBucket(group.Key, group.Count()))
                .ToList();
        }

        // Buckets with facets inside only equal buckets with the same facets inside, so compare what was counted at this level.
        private static List<(string Value, long Count)> ValuesAndCounts(IEnumerable<FacetBucket> buckets)
        {
            return buckets.Select(bucket => (bucket.Value, bucket.Count)).ToList();
        }

        private static List<FacetBucket> CountQuantities(IEnumerable<Product> products)
        {
            return products
                .Where(product => product.Quantity.HasValue)
                .GroupBy(product => product.Quantity!.Value)
                .Select(group => new FacetBucket(group.Key.ToString(CultureInfo.InvariantCulture), group.Count()))
                .ToList();
        }

        private static List<Product> WithTag(IEnumerable<Product> products, string tag)
        {
            return products.Where(product => product.Tags != null && product.Tags.Contains(tag)).ToList();
        }

        private static async Task<List<T>> ReadAllAsync<T>(IAsyncEnumerable<T> items)
        {
            var all = new List<T>();
            await foreach (var item in items)
            {
                all.Add(item);
            }

            return all;
        }

        private static Part Part(string? name, double? price)
        {
            return new Part { Name = name, Price = price };
        }

        private static TestCaseData Case(Expression<Func<Product, bool>> predicate, string name)
        {
            return new TestCaseData(predicate).SetArgDisplayNames(name);
        }

        private SolrQuery<string, Product> Tagged()
        {
            return SolrServer.Products.Where(product => product.Tag == _tag);
        }

        private Product NewProduct(string name, double? price, int? quantity, int days, string[] tags, params Part[] parts)
        {
            return new Product
            {
                Tag = _tag,
                Name = name,
                Price = price,
                Quantity = quantity,
                CreatedDate = January.AddDays(days),
                Tags = tags.Length == 0 ? null : tags.ToList(),
                Parts = parts.Length == 0 ? null : parts.ToList()
            };
        }
    }
}
