namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    public class NestedDocumentTests
    {
        private string _tag = string.Empty;

        [SetUp]
        public void Setup()
        {
            _tag = Guid.NewGuid().ToString("N");
        }

        [Test]
        public async Task GetAsync_WhenParentWhichFiltersOnChildren_ReturnsOnlyMatchingParents()
        {
            var expensiveParts = NewProduct("Expensive parts", new Part { Name = "Cheap", Price = 5 }, new Part { Name = "Expensive", Price = 50 });
            var cheapParts = NewProduct("Cheap parts", new Part { Name = "Cheap", Price = 5 });
            await SolrServer.Products.AddRangeAsync(new[] { expensiveParts, cheapParts }, SolrCommit.Soft);

            var query = new QueryBuilder(
                new Q(new ParentWhich(
                    minusNestPath: new MinusNestPath(new NestPath()),
                    plusNestPath: new PlusNestPath(
                        new NestPath(Product.Translations[nameof(Product.Parts)]),
                        new ByRange<Part>(nameof(Part.Price), 15, 100)))),
                new FQ(new ByField(nameof(Product.Tag), _tag)));

            var response = await SolrServer.Products.GetAsync(query, ignoreDefaultQueries: true);

            Assert.That(response.Response.Docs.Select(product => product.Id), Is.EqualTo(new[] { expensiveParts.Id }));
        }

        [Test]
        public async Task DeleteAsync_WhenTypeIsNotSoftDelete_RemovesTheDocumentAndItsChildren()
        {
            var part = new Part { Name = "Child", Price = 1 };
            var note = new Note { Tag = _tag, Text = "Parent", Parts = new List<Part> { part } };
            await SolrServer.Notes.AddAsync(note, SolrCommit.Soft);
            var childBeforeDelete = await CountByIdAsync(part.Id);

            await SolrServer.Notes.DeleteAsync<Note>(note.Id, SolrCommit.Soft);

            Assert.Multiple(async () =>
            {
                Assert.That(childBeforeDelete, Is.EqualTo(1));
                Assert.That(await CountByIdAsync(note.Id), Is.Zero);
                Assert.That(await CountByIdAsync(part.Id), Is.Zero);
            });
        }

        private Product NewProduct(string name, params Part[] parts)
        {
            return new Product
            {
                Tag = _tag,
                Name = name,
                CreatedDate = DateTime.UtcNow,
                Parts = parts.ToList()
            };
        }

        private static async Task<long> CountByIdAsync(string id)
        {
            var response = await SolrServer.Notes.GetAsync(new QueryBuilder(new Q(new ByField("id", id))));
            return response.Response.NumFound;
        }
    }
}
