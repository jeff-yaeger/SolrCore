namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;
    using SolrCore.Models;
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

        [Test]
        public async Task GetAsync_WhenParentWhichIsUsedWithoutIgnoringDefaultQueries_SkipsSoftDeletedParents()
        {
            var kept = NewProduct("Kept", new Part { Name = "Wheel", Price = 50 });
            var deleted = NewProduct("Deleted", new Part { Name = "Wheel", Price = 50 });
            await SolrServer.Products.AddRangeAsync(new[] { kept, deleted }, SolrCommit.Soft);
            await SolrServer.Products.DeleteAsync<Product>(deleted.Id, SolrCommit.Soft);

            var response = await SolrServer.Products.GetAsync(new QueryBuilder(
                new Q(new ParentWhich(plusNestPath: new PlusNestPath(PartsPath(), new ByRange<Part>(nameof(Part.Price), 15, 100)))),
                new FQ(new ByField(nameof(Product.Tag), _tag))));

            Assert.That(response.Response.Docs.Select(product => product.Id), Is.EqualTo(new[] { kept.Id }));
        }

        [Test]
        public async Task GetAsync_WithChildOf_ReturnsTheChildrenOfTheChosenParent()
        {
            var bike = NewProduct("Bike", new Part { Name = "Wheel", Price = 50 }, new Part { Name = "Bell", Price = 5 });
            var car = NewProduct("Car", new Part { Name = "Door", Price = 70 });
            await SolrServer.Products.AddRangeAsync(new[] { bike, car }, SolrCommit.Soft);

            var allBikeParts = await GetPartsAsync(bike.Id);
            var expensiveBikeParts = await GetPartsAsync(bike.Id, new FQ(new ByRange<Part>(nameof(Part.Price), 10, null)));

            Assert.Multiple(() =>
            {
                Assert.That(allBikeParts.Select(part => part.Name), Is.EquivalentTo(new[] { "Wheel", "Bell" }));
                Assert.That(expensiveBikeParts.Select(part => part.Name), Is.EqualTo(new[] { "Wheel" }));
            });
        }

        [Test]
        public async Task UpdateAsync_WhenAChildUpdateHasItsParentsId_ChangesOnlyThatChild()
        {
            var wheel = new Part { Name = "Wheel", Price = 50 };
            var bell = new Part { Name = "Bell", Price = 5 };
            var bike = NewProduct("Bike", wheel, bell);
            await SolrServer.Products.AddAsync(bike, SolrCommit.Soft);

            await SolrServer.Products.UpdateAsync(new PartUpdate { Id = wheel.Id, ParentId = bike.Id, Price = new Set(99.0) }, SolrCommit.Soft);

            var parts = await GetPartsAsync(bike.Id);
            Assert.Multiple(() =>
            {
                Assert.That(parts.Single(part => part.Id == wheel.Id).Price, Is.EqualTo(99.0));
                Assert.That(parts.Single(part => part.Id == bell.Id).Price, Is.EqualTo(5.0));
            });
        }

        [Test]
        public async Task UpdateAsync_WhenAChildUpdateHasNoParentId_LeavesTheChildUnchanged()
        {
            var wheel = new Part { Name = "Wheel", Price = 50 };
            var bike = NewProduct("Bike", wheel);
            await SolrServer.Products.AddAsync(bike, SolrCommit.Soft);

            var exception = await CatchSolrExceptionAsync(() => SolrServer.Products.UpdateAsync(new PartUpdate { Id = wheel.Id, Price = new Set(99.0) }, SolrCommit.Soft));

            var parts = await GetPartsAsync(bike.Id);
            Assert.Multiple(() =>
            {
                Assert.That(parts.Single().Price, Is.EqualTo(50.0));
                if (!SolrServer.IsSolrCloud)
                {
                    Assert.That(exception?.SolrMessage, Does.Contain("_root_"), "Standalone Solr refuses the update. SolrCloud may accept it on another shard and save a stray copy instead.");
                }
            });
        }

        [Test]
        public async Task UpdateAsync_WithAddOnTheParent_AddsAChild()
        {
            var bike = NewProduct("Bike", new Part { Name = "Wheel", Price = 50 });
            await SolrServer.Products.AddAsync(bike, SolrCommit.Soft);

            await SolrServer.Products.UpdateAsync(new ProductUpdate { Id = bike.Id, Parts = new Add(new[] { new Part { Name = "Seat", Price = 20 } }) }, SolrCommit.Soft);

            var parts = await GetPartsAsync(bike.Id);
            Assert.That(parts.Select(part => part.Name), Is.EquivalentTo(new[] { "Wheel", "Seat" }));
        }

        [Test]
        public async Task GetAsync_WithTheChildTransformerAndOneChild_ReadsTheChildAsAList()
        {
            var bike = NewProduct("Bike", new Part { Name = "Bell", Price = 5 });
            await SolrServer.Products.AddAsync(bike, SolrCommit.Soft);

            var response = await SolrServer.Products.GetAsync(new QueryBuilder(new Q(new ByField("id", bike.Id)), new FL(new Fields("*"), new Child())), ignoreDefaultQueries: true);

            Assert.That(response.Response.Docs.Single().Parts?.Select(part => part.Name), Is.EqualTo(new[] { "Bell" }));
        }

        [Test]
        public async Task UpdateAsync_WithRemoveOnTheParent_RemovesAChild()
        {
            var wheel = new Part { Name = "Wheel", Price = 50 };
            var bell = new Part { Name = "Bell", Price = 5 };
            var bike = NewProduct("Bike", wheel, bell);
            await SolrServer.Products.AddAsync(bike, SolrCommit.Soft);

            await SolrServer.Products.UpdateAsync(new ProductUpdate { Id = bike.Id, Parts = new Remove(new Part { Id = bell.Id, Name = null, Price = null }) }, SolrCommit.Soft);

            var parts = await GetPartsAsync(bike.Id);
            Assert.That(parts.Select(part => part.Name), Is.EqualTo(new[] { "Wheel" }));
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

        private static async Task<SolrException?> CatchSolrExceptionAsync(Func<Task> update)
        {
            try
            {
                await update();
                return null;
            }
            catch (SolrException exception)
            {
                return exception;
            }
        }

        private static NestPath PartsPath()
        {
            return new NestPath(Product.Translations[nameof(Product.Parts)]);
        }

        private static async Task<List<Part>> GetPartsAsync(string parentId, params IQuery[] filters)
        {
            var query = new QueryBuilder(new IQuery[] { new Q(new ChildOf(parents: new ByField("id", parentId))) }.Concat(filters).ToArray());
            var response = await SolrServer.Products.GetAsync<Part>(query, ignoreDefaultQueries: true);
            return response.Response.Docs;
        }

        private static async Task<long> CountByIdAsync(string id)
        {
            var response = await SolrServer.Notes.GetAsync(new QueryBuilder(new Q(new ByField("id", id))));
            return response.Response.NumFound;
        }
    }
}
