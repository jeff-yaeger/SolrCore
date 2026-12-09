namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;

    public class GetByIdTests
    {
        private readonly string _tag = Guid.NewGuid().ToString("N");

        [Test]
        public async Task GetByIdAsync_WhenTheDocumentExists_ReturnsOnlyThatDocument()
        {
            var bike = NewProduct("Bike");
            var bell = NewProduct("Bell");
            await SolrServer.Products.AddRangeAsync(new[] { bike, bell }, SolrCommit.Soft);

            var response = await SolrServer.Products.GetByIdAsync(bike.Id);

            Assert.Multiple(() =>
            {
                Assert.That(response.Response.NumFound, Is.EqualTo(1));
                Assert.That(response.Response.Docs.Single().Name, Is.EqualTo("Bike"));
            });
        }

        [Test]
        public async Task GetByIdAsync_WhenNoDocumentHasThatId_ReturnsNoDocuments()
        {
            var response = await SolrServer.Products.GetByIdAsync(Guid.NewGuid().ToString());

            Assert.That(response.Response.Docs, Is.Empty);
        }

        [TestCase("a:b")]
        [TestCase("path/to/item")]
        [TestCase("two words")]
        [TestCase("O'Brien \"quoted\"")]
        [TestCase(@"back\slash")]
        [TestCase("*")]
        [TestCase("(x) [y] {z} && || ! ^ ~ ?")]
        public async Task GetByIdAsync_WithQuerySyntaxInTheId_FindsExactlyThatDocument(string idText)
        {
            var product = NewProduct("Odd id");
            product.Id = $"{_tag}-{idText}";
            await SolrServer.Products.AddRangeAsync(new[] { product, NewProduct("Other") }, SolrCommit.Soft);

            var response = await SolrServer.Products.GetByIdAsync(product.Id);

            Assert.That(response.Response.Docs.Select(found => found.Id), Is.EqualTo(new[] { product.Id }));
        }

        [Test]
        public async Task GetByIdAsync_WhenTheDocumentIsSoftDeleted_ReturnsItOnlyWhenIgnoringDefaultQueries()
        {
            var product = NewProduct("Deleted");
            await SolrServer.Products.AddAsync(product, SolrCommit.Soft);
            await SolrServer.Products.DeleteAsync<Product>(product.Id, SolrCommit.Soft);

            var hidden = await SolrServer.Products.GetByIdAsync(product.Id);
            var included = await SolrServer.Products.GetByIdAsync(product.Id, ignoreDefaultQueries: true);

            Assert.Multiple(() =>
            {
                Assert.That(hidden.Response.Docs, Is.Empty);
                Assert.That(included.Response.Docs.Single().Active, Is.False);
            });
        }

        [Test]
        public async Task GetByIdAsync_WithAnotherType_ReadsTheDocumentAsThatType()
        {
            var product = NewProduct("Typed");
            product.Price = 12.5;
            await SolrServer.Products.AddAsync(product, SolrCommit.Soft);

            var response = await SolrServer.Products.GetByIdAsync<PriceOnly>(product.Id);

            Assert.That(response.Response.Docs.Single().Price, Is.EqualTo(12.5));
        }

        private Product NewProduct(string name)
        {
            return new Product { Tag = _tag, Name = name };
        }

        public class PriceOnly
        {
            [SolrCore.Models.SolrFieldName("price_d")]
            public double? Price { get; set; }
        }
    }
}
