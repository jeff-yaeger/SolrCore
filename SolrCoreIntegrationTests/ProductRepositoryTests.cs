namespace SolrCoreIntegrationTests
{
    using System.Globalization;
    using System.Net;
    using Models;
    using SolrCore;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    public class ProductRepositoryTests
    {
        private string _tag = string.Empty;

        [SetUp]
        public void Setup()
        {
            _tag = Guid.NewGuid().ToString("N");
        }

        [Test]
        public async Task AddAsync_ThenGetAsync_ReturnsTheSameValues()
        {
            var createdDate = new DateTime(2023, 4, 22, 13, 5, 9, 250, DateTimeKind.Utc);
            var product = NewProduct("Bike", price: 2.5, quantity: 3, createdDate: createdDate);

            await SolrServer.Products.AddAsync(product, SolrCommit.Soft);

            var found = (await SolrServer.Products.GetAsync(TaggedQuery())).Response.Docs.Single();
            Assert.Multiple(() =>
            {
                Assert.That(found.Id, Is.EqualTo(product.Id));
                Assert.That(found.Name, Is.EqualTo("Bike"));
                Assert.That(found.Price, Is.EqualTo(2.5));
                Assert.That(found.Quantity, Is.EqualTo(3));
                Assert.That(found.CreatedDate, Is.EqualTo(createdDate));
                Assert.That(found.Active, Is.True);
            });
        }

        [Test]
        public async Task GetAsync_WhenValueHasSpecialCharacters_MatchesItExactly()
        {
            const string specialName = "Bike (red) + \"fast\": 50% off/now? & more\\";
            await SolrServer.Products.AddRangeAsync(new[] { NewProduct(specialName), NewProduct("Bike") }, SolrCommit.Soft);

            var response = await SolrServer.Products.GetAsync(TaggedQuery(new ByField(nameof(Product.Name), specialName)));

            Assert.That(response.Response.Docs.Select(product => product.Name), Is.EqualTo(new[] { specialName }));
        }

        [Test]
        public async Task GetAsync_WhenValueIsEmpty_SendsAValidQuery()
        {
            await SolrServer.Products.AddAsync(NewProduct(string.Empty), SolrCommit.Soft);

            var matches = await CountAsync(new ByField(nameof(Product.Name), string.Empty));

            Assert.That(matches, Is.Zero, "Solr's default schema drops blank values, so an empty string matches nothing.");
        }

        [Test]
        public async Task GetAsync_WhenValueTriesToAddItsOwnQuery_MatchesNothing()
        {
            await SolrServer.Products.AddAsync(NewProduct("Bike"), SolrCommit.Soft);

            var response = await SolrServer.Products.GetAsync(new QueryBuilder(new Q(new ByField(nameof(Product.Name), "nothing OR *:*"))));

            Assert.That(response.Response.NumFound, Is.Zero);
        }

        [Test]
        public async Task GetAsync_WhenRangeUsesNumbersAndOpenBounds_ReturnsTheMatches()
        {
            await SolrServer.Products.AddRangeAsync(new[] { NewProduct("Ten", price: 10), NewProduct("Twenty", price: 20), NewProduct("Thirty", price: 30) }, SolrCommit.Soft);

            var between = await CountAsync(new ByRange(nameof(Product.Price), 15, 30));
            var upToFifteen = await CountAsync(new ByRange(nameof(Product.Price), null, 15));
            var fromTwenty = await CountAsync(new ByRange(nameof(Product.Price), 20, "*"));

            Assert.Multiple(() =>
            {
                Assert.That(between, Is.EqualTo(2));
                Assert.That(upToFifteen, Is.EqualTo(1));
                Assert.That(fromTwenty, Is.EqualTo(2));
            });
        }

        [Test]
        public async Task GetAsync_WhenRangeUsesDatesAndDateMath_ReturnsTheMatches()
        {
            var now = DateTime.UtcNow;
            await SolrServer.Products.AddRangeAsync(new[] { NewProduct("Old", createdDate: now.AddDays(-3)), NewProduct("New", createdDate: now.AddHours(-1)) }, SolrCommit.Soft);

            var lastTwoDays = await CountAsync(new ByRange(nameof(Product.CreatedDate), "NOW-2DAYS", "NOW"));
            var lastFourDays = await CountAsync(new ByRange(nameof(Product.CreatedDate), now.AddDays(-4), now));

            Assert.Multiple(() =>
            {
                Assert.That(lastTwoDays, Is.EqualTo(1));
                Assert.That(lastFourDays, Is.EqualTo(2));
            });
        }

        [Test]
        public async Task GetAsync_WhenCultureUsesCommaDecimals_StillMatchesDecimals()
        {
            await SolrServer.Products.AddAsync(NewProduct("Bike", price: 2.5), SolrCommit.Soft);
            var originalCulture = CultureInfo.CurrentCulture;

            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                var matches = await CountAsync(new ByField(nameof(Product.Price), 2.5));
                Assert.That(matches, Is.EqualTo(1));
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }
        }

        [Test]
        public async Task GetAsync_WhenResultIsAProjection_StillTranslatesFieldNames()
        {
            var product = NewProduct("Projected");
            await SolrServer.Products.AddAsync(product, SolrCommit.Soft);

            var response = await SolrServer.Products.GetAsync<IdResponse<string>>(TaggedQuery(new ByField(nameof(Product.Name), "Projected")));

            Assert.That(response.Response.Docs.Select(document => document.Id), Is.EqualTo(new[] { product.Id }));
        }

        [Test]
        public async Task UpdateAsync_WithAtomicUpdates_ChangesOnlyThoseFields()
        {
            var product = NewProduct("Bike", price: 2.5, quantity: 3);
            await SolrServer.Products.AddAsync(product, SolrCommit.Soft);

            await SolrServer.Products.UpdateAsync(new ProductUpdate { Id = product.Id, Name = new Set("Renamed"), Quantity = new Increment(2) }, SolrCommit.Soft);

            var found = (await SolrServer.Products.GetAsync(TaggedQuery())).Response.Docs.Single();
            Assert.Multiple(() =>
            {
                Assert.That(found.Name, Is.EqualTo("Renamed"));
                Assert.That(found.Quantity, Is.EqualTo(5));
                Assert.That(found.Price, Is.EqualTo(2.5));
            });
        }

        [Test]
        public async Task UpdateAsync_WhenSetValueIsNull_RemovesOnlyThatField()
        {
            var product = NewProduct("Bike", price: 2.5, quantity: 3);
            await SolrServer.Products.AddAsync(product, SolrCommit.Soft);

            await SolrServer.Products.UpdateAsync(new ProductUpdate { Id = product.Id, Quantity = new Set(null) }, SolrCommit.Soft);

            var found = (await SolrServer.Products.GetAsync(TaggedQuery())).Response.Docs.Single();
            Assert.Multiple(() =>
            {
                Assert.That(found.Quantity, Is.Null);
                Assert.That(found.Name, Is.EqualTo("Bike"));
                Assert.That(found.Price, Is.EqualTo(2.5));
                Assert.That(found.Active, Is.True);
            });
        }

        [Test]
        public async Task DeleteAsync_WhenTypeIsSoftDelete_HidesTheDocumentButKeepsItsFields()
        {
            var product = NewProduct("Bike", price: 2.5);
            await SolrServer.Products.AddAsync(product, SolrCommit.Soft);

            await SolrServer.Products.DeleteAsync<Product>(product.Id, SolrCommit.Soft);

            var visible = await SolrServer.Products.GetAsync(TaggedQuery());
            var everything = await SolrServer.Products.GetAsync(TaggedQuery(), ignoreDefaultQueries: true);
            var kept = everything.Response.Docs.Single();
            Assert.Multiple(() =>
            {
                Assert.That(visible.Response.NumFound, Is.Zero);
                Assert.That(kept.Active, Is.False);
                Assert.That(kept.Name, Is.EqualTo("Bike"));
                Assert.That(kept.Price, Is.EqualTo(2.5));
            });
        }

        [Test]
        public async Task DeleteAsync_WhenTypeIsDeleteAsUpdate_SendsTheInterceptorsUpdate()
        {
            var product = NewProduct("Bike");
            await SolrServer.Products.AddAsync(product, SolrCommit.Soft);

            await SolrServer.Products.DeleteAsync<ProductUpdate>(product.Id, SolrCommit.Soft);

            var kept = (await SolrServer.Products.GetAsync(TaggedQuery(), ignoreDefaultQueries: true)).Response.Docs.Single();
            Assert.Multiple(() =>
            {
                Assert.That(kept.Name, Is.EqualTo(MarkDeletedInterceptor.DeletedName));
                Assert.That(kept.Active, Is.False);
            });
        }

        [Test]
        public async Task GetAsync_WhenQueryHasSeveralClauses_ReturnsEveryMatchButNotSoftDeletedOnes()
        {
            var deleted = NewProduct("Deleted");
            await SolrServer.Products.AddRangeAsync(new[] { NewProduct("One"), NewProduct("Two"), deleted }, SolrCommit.Soft);
            await SolrServer.Products.DeleteAsync<Product>(deleted.Id, SolrCommit.Soft);

            var response = await SolrServer.Products.GetAsync(TaggedQuery(new SameOperatorQuery(
                new ByField(nameof(Product.Name), "One"),
                new ByField(nameof(Product.Name), "Two"),
                new ByField(nameof(Product.Name), "Deleted"))));

            Assert.That(response.Response.Docs.Select(product => product.Name), Is.EquivalentTo(new[] { "One", "Two" }));
        }

        [Test]
        public async Task DeleteAsync_WhenQueryMatchesSoftDeleteDocuments_HidesEveryMatch()
        {
            await SolrServer.Products.AddRangeAsync(new[] { NewProduct("One"), NewProduct("Two") }, SolrCommit.Soft);

            await SolrServer.Products.DeleteAsync<Product>(new ByField(nameof(Product.Tag), _tag), SolrCommit.Soft);

            var visible = await SolrServer.Products.GetAsync(TaggedQuery());
            var everything = await SolrServer.Products.GetAsync(TaggedQuery(), ignoreDefaultQueries: true);
            Assert.Multiple(() =>
            {
                Assert.That(visible.Response.NumFound, Is.Zero);
                Assert.That(everything.Response.NumFound, Is.EqualTo(2));
            });
        }

        [Test]
        public async Task AddAsync_WithCommitWithin_BecomesVisibleWithoutAnExplicitCommit()
        {
            await SolrServer.Products.AddAsync(NewProduct("Eventually"), SolrCommit.Within(TimeSpan.FromMilliseconds(200)));

            var stopAt = DateTime.UtcNow.AddSeconds(10);
            var found = 0L;
            while (found == 0 && DateTime.UtcNow < stopAt)
            {
                found = await CountAsync();
                await Task.Delay(TimeSpan.FromMilliseconds(100));
            }

            Assert.That(found, Is.EqualTo(1));
        }

        [Test]
        public async Task GetAsync_WhenSolrRejectsTheQuery_ThrowsSolrExceptionWithSolrsMessage()
        {
            var query = new QueryBuilder(new Q(new AllQuery()), new Sort("field_that_does_not_exist_zz"));

            var exception = (await Assert.ThrowsAsync<SolrException>(() => SolrServer.Products.GetAsync(query)))!;

            Assert.Multiple(() =>
            {
                Assert.That(exception.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(exception.SolrMessage, Does.Contain("field_that_does_not_exist_zz"));
                Assert.That(exception.RequestPath, Is.EqualTo($"solr/{SolrServer.CoreName}/select"));
            });
        }

        [Test]
        public async Task AddAsync_WhenCoreDoesNotExist_ThrowsSolrException()
        {
            var exception = (await Assert.ThrowsAsync<SolrException>(() => SolrServer.MissingCore.AddAsync(new MissingCoreDocument())))!;

            Assert.Multiple(() =>
            {
                Assert.That(exception.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
                Assert.That(exception.SolrMessage, Does.Not.Contain("<").And.Not.Contain("License"));
                Assert.That(exception.SolrMessage, Has.Length.LessThan(300));
            });
        }

        [Test]
        public async Task AddAsync_WhenTheSameTypeIsRegisteredForTwoCores_KeepsTheirDocumentsSeparate()
        {
            await SolrServer.ArchivedProducts.AddAsync(NewProduct("Archived"), SolrCommit.Soft);

            var inMainCore = await CountAsync();
            var inArchiveCore = (await SolrServer.ArchivedProducts.GetAsync(TaggedQuery())).Response.NumFound;

            Assert.Multiple(() =>
            {
                Assert.That(inMainCore, Is.Zero);
                Assert.That(inArchiveCore, Is.EqualTo(1));
            });
        }

        private Product NewProduct(string name, double? price = null, int? quantity = null, DateTime? createdDate = null)
        {
            return new Product
            {
                Tag = _tag,
                Name = name,
                Price = price,
                Quantity = quantity,
                CreatedDate = createdDate ?? DateTime.UtcNow
            };
        }

        private QueryBuilder TaggedQuery(Query? query = null)
        {
            return new QueryBuilder(
                new Q(query ?? new AllQuery()),
                new FQ(new ByField(nameof(Product.Tag), _tag)));
        }

        private async Task<long> CountAsync(Query? query = null)
        {
            var response = await SolrServer.Products.GetAsync(TaggedQuery(query));
            return response.Response.NumFound;
        }
    }
}
