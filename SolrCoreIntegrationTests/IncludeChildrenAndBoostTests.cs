namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Repository;

    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class IncludeChildrenAndBoostTests
    {
        private const string Apostrophe = "it's";
        private const string Backslash = @"a\b";

        private static readonly string[] PartNames = Enumerable.Range(1, 12).Select(number => $"Part {number}").Append(Apostrophe).Append(Backslash).ToArray();

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private readonly bool _useJsonContext;

        public IncludeChildrenAndBoostTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        private ISolrRepository<string, Product> Products => SolrServer.GetProducts(_useJsonContext);

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            var bike = new Product
            {
                Tag = _tag,
                Name = "Bike",
                Parts = PartNames.Select((name, index) => new Part { Name = name, Price = index + 1 }).ToList()
            };
            var bell = new Product { Tag = _tag, Name = "Bell" };
            var scooter = new Product { Tag = _tag, Name = "Scooter", Parts = new List<Part> { new Part { Name = "Deck", Price = 30 } } };
            await Products.AddRangeAsync(new[] { bike, bell, scooter }, SolrCommit.Hard);
        }

        [Test]
        public async Task IncludeChildren_WhenCalled_ReturnsEveryPartInTheOrderTheyWereSaved()
        {
            var bike = await Tagged().Where(product => product.Name == "Bike").IncludeChildren(product => product.Parts).FirstOrDefaultAsync();
            var withoutChildren = await Tagged().Where(product => product.Name == "Bike").FirstOrDefaultAsync();
            var bell = await Tagged().Where(product => product.Name == "Bell").IncludeChildren(product => product.Parts).FirstOrDefaultAsync();

            Assert.Multiple(() =>
            {
                Assert.That(bike?.Parts?.Select(part => part.Name), Is.EqualTo(PartNames));
                Assert.That(withoutChildren?.Parts, Is.Null);
                Assert.That(bell?.Parts, Is.Null);
            });
        }

        [Test]
        public async Task IncludeChildren_WithAFilter_ReturnsOnlyMatchingParts()
        {
            var cheap = await Bike().IncludeChildren(product => product.Parts, part => part.Price <= 2 || part.Name == Apostrophe || part.Name == Backslash).FirstOrDefaultAsync();
            var none = await Bike().IncludeChildren(product => product.Parts, part => part.Name == "No such part").FirstOrDefaultAsync();

            Assert.Multiple(() =>
            {
                Assert.That(cheap?.Parts?.Select(part => part.Name), Is.EqualTo(new[] { "Part 1", "Part 2", Apostrophe, Backslash }));
                Assert.That(none?.Parts, Is.Null);
            });
        }

        // Solr sends the children as an object instead of a list when the parent has only one.
        [Test]
        public async Task IncludeChildren_WhenOneChildComesBack_ReadsItAsAList()
        {
            var onePart = await Bike().IncludeChildren(product => product.Parts, part => part.Name == Apostrophe).FirstOrDefaultAsync();
            var limitOne = await Bike().IncludeChildren(product => product.Parts, limit: 1).FirstOrDefaultAsync();
            var scooter = await Tagged().Where(product => product.Name == "Scooter").IncludeChildren(product => product.Parts).FirstOrDefaultAsync();
            var all = await Tagged().IncludeChildren(product => product.Parts).OrderBy(product => product.Name).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(onePart?.Parts?.Select(part => part.Name), Is.EqualTo(new[] { Apostrophe }));
                Assert.That(limitOne?.Parts?.Select(part => part.Name), Is.EqualTo(new[] { "Part 1" }));
                Assert.That(scooter?.Parts?.Select(part => (part.Name, part.Price)), Is.EqualTo(new[] { ("Deck", (double?)30) }));
                Assert.That(all.Select(product => product.Parts?.Count ?? 0), Is.EqualTo(new[] { 0, PartNames.Length, 1 }));
            });
        }

        [Test]
        public async Task IncludeChildren_WithALimit_ReturnsTheFirstParts()
        {
            var bike = await Bike().IncludeChildren(product => product.Parts, part => part.Price > 3, limit: 2).FirstOrDefaultAsync();

            Assert.That(bike?.Parts?.Select(part => part.Name), Is.EqualTo(new[] { "Part 4", "Part 5" }));
        }

        [Test]
        public async Task IncludeChildren_WithOtherWaysToRead_ReturnsThePartsEveryTime()
        {
            var query = Bike().Search(product => product.Name == "Bike").IncludeChildren(product => product.Parts, limit: 3);

            var scored = await query.ToScoredListAsync();
            var paged = new List<Product>();
            await foreach (var product in query.AsAsyncEnumerable(pageSize: 1))
            {
                paged.Add(product);
            }

            var selected = await query.Select(product => product.Parts!.Count).ToListAsync();
            var grouped = await query.GroupBy(product => product.Name).ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(scored.Single().Document.Parts, Has.Count.EqualTo(3));
                Assert.That(scored.Single().Score, Is.GreaterThan(0));
                Assert.That(paged.Single().Parts, Has.Count.EqualTo(3));
                Assert.That(selected, Is.EqualTo(new[] { 3 }));
                Assert.That(grouped.Single().DocList.Docs.Single().Parts, Has.Count.EqualTo(3));
            });
        }

        [Test]
        public async Task IncludeChildren_WithOneChildAndOtherWaysToRead_ReturnsThePartEveryTime()
        {
            var query = Tagged().Search(product => product.Name == "Scooter").IncludeChildren(product => product.Parts);

            var scored = await query.ToScoredListAsync();
            var paged = new List<Product>();
            await foreach (var product in query.AsAsyncEnumerable(pageSize: 1))
            {
                paged.Add(product);
            }

            var selected = await query.Select(product => product.Parts!.Count).ToListAsync();
            var grouped = await query.GroupBy(product => product.Name).ToListAsync();
            var response = await query.ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(scored.Single().Document.Parts, Has.Count.EqualTo(1));
                Assert.That(paged.Single().Parts, Has.Count.EqualTo(1));
                Assert.That(selected, Is.EqualTo(new[] { 1 }));
                Assert.That(grouped.Single().DocList.Docs.Single().Parts, Has.Count.EqualTo(1));
                Assert.That(response.Response.Docs.Single().Parts, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public async Task IncludeChildren_NextToAnAnyFilter_ReturnsTheParentsWithTheirParts()
        {
            var products = await Tagged()
                .Where(product => product.Parts!.Any(part => part.Name == Apostrophe))
                .IncludeChildren(product => product.Parts, part => part.Name == Apostrophe)
                .ToListAsync();

            Assert.That(products.Single().Parts?.Single().Name, Is.EqualTo(Apostrophe));
        }

        [TestCase("Bell", "Bike")]
        [TestCase("Bike", "Bell")]
        public async Task Boost_InASearch_PutsTheBoostedMatchFirst(string boosted, string other)
        {
            var products = await Tagged().Search(product => Solr.Boost(product.Name == boosted, 100) || product.Name == other).ToListAsync();

            Assert.That(products.Select(product => product.Name), Is.EqualTo(new[] { boosted, other }));
        }

        [Test]
        public async Task Boost_OnAChildConditionOrWithZero_IsAcceptedBySolr()
        {
            var byChild = await Tagged().Search(product => Solr.Boost(product.Parts!.Any(part => part.Name == Apostrophe), 100) || product.Name == "Bell").ToListAsync();
            var zero = await Tagged().Search(product => Solr.Boost(product.Name == "Bike", 0) || product.Name == "Bell").ToListAsync();

            Assert.Multiple(() =>
            {
                Assert.That(byChild.Select(product => product.Name), Is.EqualTo(new[] { "Bike", "Bell" }));
                Assert.That(zero.Select(product => product.Name), Is.EqualTo(new[] { "Bell", "Bike" }));
            });
        }

        private SolrQuery<string, Product> Tagged()
        {
            return Products.Where(product => product.Tag == _tag);
        }

        private SolrQuery<string, Product> Bike()
        {
            return Tagged().Where(product => product.Name == "Bike");
        }
    }
}
