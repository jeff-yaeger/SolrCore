namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;
    using SolrCore.Linq;

    // Reads every product a page at a time while other products are added and deleted, the way a long export runs on a live core.
    public class PagingDuringWritesTests
    {
        private const int KeptCount = 300;
        private const int ChurnCount = 300;

        [TestCase(false)]
        [TestCase(true)]
        public async Task AsAsyncEnumerable_WhileOtherProductsChange_ReturnsEveryUntouchedProductOnce(bool sortByPrice)
        {
            var random = new Random(sortByPrice ? 1 : 2);
            var tag = Guid.NewGuid().ToString("N");
            var kept = Enumerable.Range(0, KeptCount).Select(index => new Product { Tag = tag, Name = "Kept", Price = random.Next(100) }).ToList();
            var churn = Enumerable.Range(0, ChurnCount).Select(index => new Product { Tag = tag, Name = "Churn", Price = random.Next(100) }).ToList();
            await SolrServer.Products.AddRangeAsync(kept.Concat(churn.Take(ChurnCount / 2)), SolrCommit.Hard);

            var query = SolrServer.Products.Where(product => product.Tag == tag);
            if (sortByPrice)
            {
                query = query.OrderBy(product => product.Price);
            }

            var read = new List<Product>();
            var writes = Task.Run(async () =>
            {
                for (var index = 0; index < ChurnCount / 2; index++)
                {
                    await SolrServer.Products.DeleteAsync<Product>(churn[index].Id, SolrCommit.Soft);
                    await SolrServer.Products.AddAsync(churn[(ChurnCount / 2) + index], SolrCommit.Soft);
                }
            });
            await foreach (var product in query.AsAsyncEnumerable(pageSize: 7))
            {
                read.Add(product);
            }

            await writes;
            var readIds = read.Select(product => product.Id).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(readIds, Is.Unique, "no product twice");
                Assert.That(kept.Select(product => product.Id), Is.SubsetOf(readIds), "every untouched product");
                Assert.That(readIds, Is.SubsetOf(kept.Concat(churn).Select(product => product.Id)), "nothing else");
            });
        }
    }
}
