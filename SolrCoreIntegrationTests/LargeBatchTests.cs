namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    public class LargeBatchTests
    {
        private string _tag = string.Empty;

        [SetUp]
        public void Setup()
        {
            _tag = Guid.NewGuid().ToString("N");
        }

        [Test]
        public async Task AddRangeAsync_WhenBatchHasTwentyThousandDocuments_AddsEveryOne()
        {
            var products = Enumerable.Range(0, 20_000).Select(number => NewProduct($"Product {number}")).ToArray();

            await SolrServer.Products.AddRangeAsync(products, SolrCommit.Hard);

            Assert.That(await CountProductsAsync(), Is.EqualTo(20_000));
        }

        [Test]
        public async Task AddRangeAsync_WithOverwriteProtectionAndThreeThousandDocuments_AddsEveryOneWithANewId()
        {
            var tickets = Enumerable.Range(0, 3_000).Select(_ => new Ticket { Tag = _tag }).ToArray();

            await SolrServer.Tickets.AddRangeAsync(tickets, SolrCommit.Hard);

            var response = await SolrServer.Tickets.GetAsync(new QueryBuilder(new Q(new ByField(nameof(Ticket.Tag), _tag)), new Rows(0)));
            Assert.Multiple(() =>
            {
                Assert.That(response.Response.NumFound, Is.EqualTo(3_000));
                Assert.That(tickets.Select(ticket => ticket.Id).Distinct().Count(), Is.EqualTo(3_000));
            });
        }

        [Test]
        public async Task AddRangeAsync_WithOverwriteProtection_GivesEveryDocumentANewIdAndKeepsTheExistingOne()
        {
            var existing = new Ticket { Tag = _tag };
            await SolrServer.Tickets.AddAsync(existing, SolrCommit.Hard);
            var existingId = existing.Id;

            var tickets = Enumerable.Range(0, 50).Select(_ => new Ticket { Tag = _tag, Id = existingId }).ToArray();
            await SolrServer.Tickets.AddRangeAsync(tickets, SolrCommit.Hard);

            var response = await SolrServer.Tickets.GetAsync(new QueryBuilder(new Q(new ByField(nameof(Ticket.Tag), _tag)), new Rows(0)));
            Assert.Multiple(() =>
            {
                Assert.That(response.Response.NumFound, Is.EqualTo(51));
                Assert.That(tickets.Select(ticket => ticket.Id), Has.None.EqualTo(existingId));
            });
        }

        [Test]
        public async Task DeleteAsync_WhenQueryMatchesMoreThanTenSoftDeleteDocuments_HidesEveryMatch()
        {
            await SolrServer.Products.AddRangeAsync(Enumerable.Range(0, 25).Select(number => NewProduct($"Product {number}")), SolrCommit.Hard);

            await SolrServer.Products.DeleteAsync<Product>(new ByField(nameof(Product.Tag), _tag), SolrCommit.Hard);

            Assert.Multiple(async () =>
            {
                Assert.That(await CountProductsAsync(), Is.Zero);
                Assert.That(await CountProductsAsync(ignoreDefaultQueries: true), Is.EqualTo(25));
            });
        }

        [Test]
        public async Task DeleteAllAsync_WhenCoreHasMoreThanTenSoftDeleteDocuments_HidesEveryOne()
        {
            await SolrServer.ArchivedProducts.AddRangeAsync(Enumerable.Range(0, 25).Select(number => NewProduct($"Product {number}")), SolrCommit.Hard);

            await SolrServer.ArchivedProducts.DeleteAllAsync<Product>(SolrCommit.Hard);

            var visible = await SolrServer.ArchivedProducts.GetAsync(TaggedQuery(new Rows(0)));
            var everything = await SolrServer.ArchivedProducts.GetAsync(TaggedQuery(new Rows(0)), ignoreDefaultQueries: true);
            Assert.Multiple(() =>
            {
                Assert.That(visible.Response.NumFound, Is.Zero);
                Assert.That(everything.Response.NumFound, Is.EqualTo(25));
            });
        }

        [Test]
        public async Task GetAsync_WhenQueryIsOverFiftyThousandCharacters_ReturnsTheMatches()
        {
            var names = Enumerable.Range(0, 1_000).Select(number => $"A product name long enough to make the query big {number}").ToArray();
            await SolrServer.Products.AddRangeAsync(names.Select(name => NewProduct(name)), SolrCommit.Hard);
            var byName = names.Select(name => (IQuery)new ByField(nameof(Product.Name), name)).ToArray();
            var query = TaggedQuery(new Q(new SameOperatorQuery(byName)), new QOperator(QueryOperator.Or), new Rows(0));

            var response = await SolrServer.Products.GetAsync(query);

            Assert.Multiple(() =>
            {
                Assert.That(query.Render(new Builder()).Length, Is.GreaterThan(50_000));
                Assert.That(response.Response.NumFound, Is.EqualTo(1_000));
            });
        }

        [Test]
        public async Task AddAsync_WhenTwoHundredRequestsRunAtOnce_AddsEveryDocument()
        {
            var writes = Enumerable.Range(0, 200).Select(number => SolrServer.Products.AddAsync(NewProduct($"Product {number}"), SolrCommit.None));

            await Task.WhenAll(writes);
            await SolrServer.Products.AddAsync(NewProduct("Last"), SolrCommit.Hard);

            var reads = Enumerable.Range(0, 200).Select(_ => CountProductsAsync());
            var counts = await Task.WhenAll(reads);
            Assert.That(counts, Has.All.EqualTo(201));
        }

        private Product NewProduct(string name, int? quantity = null)
        {
            return new Product
            {
                Tag = _tag,
                Name = name,
                Quantity = quantity,
                CreatedDate = DateTime.UtcNow
            };
        }

        private QueryBuilder TaggedQuery(params SolrCore.QueryBuilder.Query[] parameters)
        {
            return new QueryBuilder(parameters.Prepend(new FQ(new ByField(nameof(Product.Tag), _tag))).ToArray());
        }

        private async Task<long> CountProductsAsync(bool ignoreDefaultQueries = false)
        {
            var response = await SolrServer.Products.GetAsync(TaggedQuery(new Q(new AllQuery()), new Rows(0)), ignoreDefaultQueries);
            return response.Response.NumFound;
        }

        [Test]
        public async Task DeleteAllAsync_WhenCoreHasTwentyFiveThousandSoftDeleteDocuments_HidesEveryOne()
        {
            await SolrServer.ArchivedProducts.AddRangeAsync(Enumerable.Range(0, 25_000).Select(number => NewProduct($"Product {number}")), SolrCommit.Hard);

            await SolrServer.ArchivedProducts.DeleteAllAsync<Product>(SolrCommit.Hard);

            var visible = await SolrServer.ArchivedProducts.GetAsync(TaggedQuery(new Rows(0)));
            var everything = await SolrServer.ArchivedProducts.GetAsync(TaggedQuery(new Rows(0)), ignoreDefaultQueries: true);
            Assert.Multiple(() =>
            {
                Assert.That(visible.Response.NumFound, Is.Zero);
                Assert.That(everything.Response.NumFound, Is.EqualTo(25_000));
            });
        }

        [Test]
        public async Task GetAsync_WhenTheQueryHasNoRows_ReturnsTenOfTheMatches()
        {
            await SolrServer.Products.AddRangeAsync(Enumerable.Range(0, 15).Select(number => NewProduct($"Product {number}")), SolrCommit.Hard);

            var response = await SolrServer.Products.GetAsync(TaggedQuery(new Q(new AllQuery())));

            Assert.Multiple(() =>
            {
                Assert.That(response.Response.NumFound, Is.EqualTo(15));
                Assert.That(response.Response.Docs, Has.Count.EqualTo(10));
            });
        }

        [Test]
        public async Task GetAsync_WhenPagingDeepIntoTwentyThousandDocuments_ReturnsTheRightPage()
        {
            await SolrServer.Products.AddRangeAsync(Enumerable.Range(0, 20_000).Select(number => NewProduct($"Product {number}", quantity: number)), SolrCommit.Hard);

            var lastPartialPage = await GetPageAsync(start: 19_995, rows: 10);
            var pastTheEnd = await GetPageAsync(start: 20_000, rows: 10);

            Assert.Multiple(() =>
            {
                Assert.That(lastPartialPage.Response.Docs.Select(product => product.Quantity), Is.EqualTo(new int?[] { 19_995, 19_996, 19_997, 19_998, 19_999 }));
                Assert.That(pastTheEnd.Response.Docs, Is.Empty);
                Assert.That(pastTheEnd.Response.NumFound, Is.EqualTo(20_000));
            });
        }

        private async Task<SolrCore.Models.SolrResponse<Product>> GetPageAsync(int start, int rows)
        {
            return await SolrServer.Products.GetAsync(TaggedQuery(new Q(new AllQuery()), new Sort(nameof(Product.Quantity)), new Start(start), new Rows(rows)));
        }
    }
}
