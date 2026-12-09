namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Models;
    using SolrCore.Repository;

    // Sends random atomic updates, one at a time and in batches, makes the same changes in C#, and expects each product to end up the same.
    // Unlike a whole document, an atomic update keeps blank values, so the C# side keeps them too.
    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class RandomAtomicUpdateTests
    {
        private const int ProductCount = 40;
        private const int StepsPerProduct = 8;

        private static readonly string?[] Names = { "Bike", "bike", "O'Brien", @"C:\bolt", "AND", null };
        private static readonly string[] TagValues = { "red", "blue", "red blue", "a:b", "" };

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private readonly bool _useJsonContext;
        private readonly Dictionary<string, Product> _expected = new();
        private readonly Dictionary<string, List<string>> _steps = new();

        public RandomAtomicUpdateTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        private ISolrRepository<string, Product> Products => SolrServer.GetProducts(_useJsonContext);

        [OneTimeSetUp]
        public async Task AddAndUpdateProductsAsync()
        {
            var random = new Random(20261212);
            var products = Enumerable.Range(0, ProductCount).Select(_ => LinqRandomConditionTests.CreateProduct(random)).ToList();
            products.ForEach(product => product.Tag = _tag);
            await Products.AddRangeAsync(products, SolrCommit.None);

            foreach (var product in products)
            {
                _expected[product.Id] = product;
                _steps[product.Id] = new List<string>();
                var batch = new List<RandomUpdate>();
                for (var step = 0; step < StepsPerProduct; step++)
                {
                    var update = CreateUpdate(random, product, _steps[product.Id], out var emptiesAField);

                    // Solr can fail with a NullPointerException when a later update changes a field an uncommitted update emptied, so commit those, as the README says.
                    if (emptiesAField)
                    {
                        await SendAsync(batch);
                        await Products.UpdateAsync(update, SolrCommit.Soft);
                        continue;
                    }

                    if (random.Next(2) == 0)
                    {
                        batch.Add(update);
                        continue;
                    }

                    await SendAsync(batch);
                    await Products.UpdateAsync(update, SolrCommit.None);
                }

                await SendAsync(batch);
            }

            using var client = new HttpClient { BaseAddress = SolrServer.Address };
            using var commit = await client.GetAsync($"solr/{SolrServer.CoreName}/update?commit=true");
            commit.EnsureSuccessStatusCode();
        }

        [TestCaseSource(nameof(ProductIndexes))]
        public async Task Updates_InARandomOrder_LeaveTheProductTheWayCSharpDoes(int index)
        {
            var id = _expected.Keys.ElementAt(index);
            var expected = _expected[id];

            var actual = await Products.Where(product => product.Id == id).IncludeChildren(product => product.Parts).FirstOrDefaultAsync();

            Assert.That(actual, Is.Not.Null, string.Join(Environment.NewLine, _steps[id]));
            Assert.Multiple(() =>
            {
                var steps = Environment.NewLine + string.Join(Environment.NewLine, _steps[id]);
                Assert.That(actual!.Name, Is.EqualTo(expected.Name), "Name" + steps);
                Assert.That(actual.Price, Is.EqualTo(expected.Price).Within(1e-9), "Price" + steps);
                Assert.That(actual.Quantity, Is.EqualTo(expected.Quantity), "Quantity" + steps);
                Assert.That(actual.Tags, Is.EqualTo(expected.Tags), "Tags" + steps);
                Assert.That(actual.CreatedDate, Is.EqualTo(expected.CreatedDate), "CreatedDate" + steps);
                Assert.That(DescribeParts(actual.Parts), Is.EquivalentTo(DescribeParts(expected.Parts)), "Parts" + steps);
            });
        }

        private static IEnumerable<string> DescribeParts(List<Part>? parts)
        {
            return (parts ?? new List<Part>()).Select(part => $"{part.Name}: {part.Price}");
        }

        private static IEnumerable<int> ProductIndexes()
        {
            return Enumerable.Range(0, ProductCount);
        }

        private async Task SendAsync(List<RandomUpdate> batch)
        {
            if (batch.Count > 0)
            {
                await Products.UpdateRangeAsync(batch.ToList(), SolrCommit.None);
                batch.Clear();
            }
        }

        private static RandomUpdate CreateUpdate(Random random, Product expected, List<string> steps, out bool emptiesAField)
        {
            var update = new RandomUpdate { Id = expected.Id };
            emptiesAField = false;
            switch (random.Next(10))
            {
                case 0:
                    var name = Names[random.Next(Names.Length)];
                    update.Name = new Set(name!);
                    emptiesAField = name == null;
                    expected.Name = name;
                    steps.Add($"Name = Set({name ?? "null"})");
                    break;
                case 1:
                    var quantity = random.Next(-5, 6);
                    update.Quantity = new Increment(quantity);
                    expected.Quantity = (expected.Quantity ?? 0) + quantity;
                    steps.Add($"Quantity += {quantity}");
                    break;
                case 2:
                    var price = random.Next(-100, 100) / 4.0;
                    update.Price = new Increment(price);
                    expected.Price = (expected.Price ?? 0) + price;
                    steps.Add($"Price += {price}");
                    break;
                case 3:
                    var newPrice = random.Next(3) == 0 ? (double?)null : random.Next(0, 50);
                    update.Price = new Set(newPrice!);
                    emptiesAField = newPrice == null;
                    expected.Price = newPrice;
                    steps.Add($"Price = Set({newPrice?.ToString() ?? "null"})");
                    break;
                case 4:
                    var added = RandomTags(random);
                    update.Tags = new Add(added);
                    expected.Tags = Normalize((expected.Tags ?? new List<string>()).Concat(added));
                    steps.Add($"Tags.Add([{string.Join("|", added)}])");
                    break;
                case 5:
                    var distinct = RandomTags(random);
                    update.Tags = new AddDistinct(distinct);
                    var withDistinct = expected.Tags ?? new List<string>();
                    foreach (var tag in distinct.Where(tag => !withDistinct.Contains(tag)))
                    {
                        withDistinct.Add(tag);
                    }

                    expected.Tags = Normalize(withDistinct);
                    steps.Add($"Tags.AddDistinct([{string.Join("|", distinct)}])");
                    break;
                case 6:
                    var removed = RandomTags(random);
                    update.Tags = new Remove(removed);
                    emptiesAField = true;
                    expected.Tags = Normalize((expected.Tags ?? new List<string>()).Where(tag => !removed.Contains(tag)));
                    steps.Add($"Tags.Remove([{string.Join("|", removed)}])");
                    break;
                case 7:
                    var replaced = RandomTags(random);
                    update.Tags = new Set(replaced);
                    expected.Tags = Normalize(replaced);
                    steps.Add($"Tags = Set([{string.Join("|", replaced)}])");
                    break;
                case 8:
                    var date = new DateTime(2020 + random.Next(10), 1 + random.Next(12), 1 + random.Next(28), random.Next(24), 0, 0, DateTimeKind.Utc);
                    update.CreatedDate = new Set(date);
                    expected.CreatedDate = date;
                    steps.Add($"CreatedDate = Set({date:O})");
                    break;
                default:
                    update.Quantity = new Set(null!);
                    emptiesAField = true;
                    expected.Quantity = null;
                    steps.Add("Quantity = Set(null)");
                    break;
            }

            return update;
        }

        private static List<string> RandomTags(Random random)
        {
            return Enumerable.Range(0, random.Next(1, 4)).Select(_ => TagValues[random.Next(TagValues.Length)]).ToList();
        }

        private static List<string>? Normalize(IEnumerable<string> tags)
        {
            var list = tags.ToList();
            return list.Count == 0 ? null : list;
        }

        public class RandomUpdate
        {
            [SolrFieldName("id")]
            public string Id { get; set; } = string.Empty;

            [SolrFieldName("name_s")]
            public IUpdate? Name { get; set; }

            [SolrFieldName("price_d")]
            public IUpdate? Price { get; set; }

            [SolrFieldName("quantity_i")]
            public IUpdate? Quantity { get; set; }

            [SolrFieldName("tags_ss")]
            public IUpdate? Tags { get; set; }

            [SolrFieldName("createdDate_dt")]
            public IUpdate? CreatedDate { get; set; }
        }
    }
}
