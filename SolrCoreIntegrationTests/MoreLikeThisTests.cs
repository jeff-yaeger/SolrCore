namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Query;
    using SolrCore.Repository;

    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class MoreLikeThisTests
    {
        private const string HardId = @"it's a ""hard"" id: (1) \ {2}";

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private readonly bool _useJsonContext;
        private Product _red = new();

        public MoreLikeThisTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        private ISolrRepository<string, Product> Products => SolrServer.GetProducts(_useJsonContext);

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            _red = Create("Red", "Red mountain bike with a steel frame and disc brakes");
            var products = new[]
            {
                _red,
                Create("Blue", "Blue mountain bike with an aluminium frame and disc brakes"),
                Create("Road", "Road bike with a carbon frame and rim brakes"),
                Create("Basket", "Wicker basket for the front of a bike"),
                Create("Bell", "Loud brass bell for handlebars"),
                Create("Green", "Green mountain bike with a steel frame and disc brakes"),
                Create("Hard", "Red mountain bike with a steel frame and disc brakes", HardId)
            };
            await Products.AddRangeAsync(products, SolrCommit.Hard);
            await Products.DeleteAsync<Product>(products.Single(product => product.Name == "Green").Id, SolrCommit.Hard);
        }

        [Test]
        public async Task SearchSimilar_WhenCalled_ReturnsTheDocumentsSharingTheMostWordsFirstWithoutTheDocumentItself()
        {
            var products = await Tagged().Where(product => product.Name != "Hard").SearchSimilar(_red.Id, product => product.Description).Take(10).ToListAsync();

            Assert.Multiple(() =>
            {
                // On SolrCloud, each shard scores with its own word counts, so the order across shards isn't reliable.
                if (!SolrServer.IsSolrCloud)
                {
                    Assert.That(products.First().Name, Is.EqualTo("Blue"));
                }

                Assert.That(products.Select(product => product.Name), Is.EquivalentTo(new[] { "Blue", "Road", "Basket" }));
            });
        }

        [Test]
        public async Task SearchSimilar_WithASoftDeletedMatch_LeavesItOut()
        {
            var products = await Tagged().SearchSimilar(_red.Id, product => product.Description).Take(10).ToListAsync();

            Assert.That(products.Select(product => product.Name), Has.No.Member("Green"));
        }

        [Test]
        public async Task SearchSimilar_WithAnIdFullOfQueryCharacters_FindsTheSimilarDocuments()
        {
            var products = await Tagged().SearchSimilar(HardId, product => product.Description).Take(10).ToListAsync();

            Assert.That(products.Select(product => product.Name), Is.EquivalentTo(new[] { "Red", "Blue", "Road", "Basket" }));
        }

        [Test]
        public async Task SearchSimilar_WithAnotherSearch_ReturnsOnlyDocumentsMatchingBoth()
        {
            var products = await Tagged().SearchSimilar(_red.Id, product => product.Description).Search(product => product.Name == "Road").ToListAsync();

            Assert.That(products.Select(product => product.Name), Is.EqualTo(new[] { "Road" }));
        }

        [Test]
        public async Task SearchSimilar_WithTwoProperties_UsesWordsFromBoth()
        {
            var products = await Tagged().SearchSimilar(_red.Id, product => product.Description, product => product.Tags).Take(10).ToListAsync();

            Assert.That(products.Select(product => product.Name), Is.EquivalentTo(new[] { "Blue", "Road", "Basket", "Bell", "Hard" }));
        }

        [Test]
        public async Task MoreLikeThis_ThroughSearch_ReturnsTheSameAsSearchSimilar()
        {
            var query = new MoreLikeThis(_red.Id, new[] { nameof(Product.Description) }, minimumTermFrequency: 1, minimumDocumentFrequency: 1);

            var products = await Tagged().Search(query).Take(10).ToListAsync();

            Assert.That(products.Select(product => product.Name), Is.EquivalentTo(new[] { "Blue", "Road", "Basket", "Hard" }));
        }

        [Test]
        public async Task SearchSimilar_WithAnIdNoDocumentHas_ThrowsSolrException()
        {
            await Assert.ThrowsAsync<SolrException>(() => Tagged().SearchSimilar("no such id " + _tag, product => product.Description).ToListAsync());
        }

        private Product Create(string name, string description, string? id = null)
        {
            var product = new Product { Tag = _tag, Name = name, Description = description, Tags = new List<string> { "shared" } };
            if (id != null)
            {
                product.Id = id;
            }

            return product;
        }

        private SolrQuery<string, Product> Tagged()
        {
            return Products.Where(product => product.Tag == _tag);
        }
    }
}
