namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;
    using SolrCore.Autocompletion;
    using SolrCore.Linq;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class AutocompleteTests
    {
        private readonly string _tag = Guid.NewGuid().ToString("N");
        private readonly bool _useJsonContext;

        public AutocompleteTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        private ISolrRepository<string, Product> Products => SolrServer.GetProducts(_useJsonContext);

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            var products = new List<Product>
            {
                Create("Bike Helmet", 40),
                Create("Bike Helmet", 60),
                Create("Bike Lock", 15),
                Create("Bike to bike", 5),
                Create("Bikini", 30),
                Create("Mountain Bike", 900),
                Create("Mountain Bike", 1200),
                Create("Mountain Bike", 700),
                Create("Red bike", 250),
                Create("E-Bike Charger", 80),
                Create("(Bike) Bell", 12),
                Create("Motorbike", 5000),
                Create("Électrique Bike", 1500),
                Create("C++ Bike Manual", 20),
                Create(@"Back\Slash Stand", 25),
                Create(@"Mode\Extra Light", 35),
                Create("\U0001F6B2 Rental Desk", 45),
                Create("Model 3000 Lamp", 55),
                Create(null, 10)
            };
            products[1].Description = "Quokkawood shell with quokkas painted on";
            products[0].Tags = new List<string> { "bike", "biking gear", "safety" };
            products[5].Tags = new List<string> { "bike", "mountain biking" };
            var deleted = Create("Bike Helmet", 50);
            await SolrServer.Products.AddRangeAsync(products.Append(deleted), SolrCommit.Hard);
            await SolrServer.Products.UpdateAsync(new ProductUpdate { Id = deleted.Id, Active = new Set(false) }, SolrCommit.Hard);
        }

        [Test]
        public async Task AutocompleteAsync_WithTheStartOfAWord_ReturnsValuesThatStartWithItThenValuesWithAWordThatDoes()
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Name, "bik");

            Assert.That(completions, Is.EqualTo(new[]
            {
                new Completion("Bike Helmet", 2),
                new Completion("Bike Lock", 1),
                new Completion("Bike to bike", 1),
                new Completion("Bikini", 1),
                new Completion("Mountain Bike", 3),
                new Completion("(Bike) Bell", 1),
                new Completion("C++ Bike Manual", 1),
                new Completion("E-Bike Charger", 1),
                new Completion("Red bike", 1),
                new Completion("Électrique Bike", 1)
            }));
        }

        [Test]
        public async Task AutocompleteAsync_WithoutAnyWord_ReturnsOnlyValuesThatStartWithTheText()
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Name, "bik", anyWord: false);

            Assert.That(completions.Select(completion => completion.Text), Is.EqualTo(new[] { "Bike Helmet", "Bike Lock", "Bike to bike", "Bikini" }));
        }

        [Test]
        public async Task AutocompleteAsync_WithACount_ReturnsThatMany()
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Name, "bik", count: 2);

            Assert.That(completions.Select(completion => completion.Text), Is.EqualTo(new[] { "Bike Helmet", "Bike Lock" }));
        }

        [TestCase("BIKE H")]
        [TestCase("bike h")]
        [TestCase("  Bike He")]
        public async Task AutocompleteAsync_WithAnyCaseAndSpaces_MatchesTheWholeText(string text)
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Name, text);

            Assert.That(completions, Is.EqualTo(new[] { new Completion("Bike Helmet", 2) }));
        }

        [TestCase("élec")]
        [TestCase("ÉLEC")]
        public async Task AutocompleteAsync_WithAccentedLetters_IgnoresTheirCase(string text)
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Name, text);

            Assert.That(completions.Select(completion => completion.Text), Is.EqualTo(new[] { "Électrique Bike" }));
        }

        [TestCase("c++", "C++ Bike Manual")]
        [TestCase("(bike)", "(Bike) Bell")]
        [TestCase("e-b", "E-Bike Charger")]
        public async Task AutocompleteAsync_WithRegularExpressionCharacters_MatchesThemAsText(string text, string expected)
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Name, text);

            Assert.That(completions.Select(completion => completion.Text), Is.EqualTo(new[] { expected }));
        }

        [TestCase("bik.*")]
        [TestCase("b?ke")]
        [TestCase("motorbike2")]
        [TestCase("ike")]
        public async Task AutocompleteAsync_WithTextNoValueStartsWithOrHasAWordStartingWith_ReturnsNothing(string text)
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Name, text);

            Assert.That(completions, Is.Empty);
        }

        [Test]
        public async Task AutocompleteAsync_WithAWhere_CompletesFromTheMatchesOnly()
        {
            var completions = await Tagged().Where(product => product.Price < 100).AutocompleteAsync(product => product.Name, "bik");

            Assert.That(completions.Select(completion => completion.Text), Is.EqualTo(new[] { "Bike Helmet", "Bike Lock", "Bike to bike", "Bikini", "(Bike) Bell", "C++ Bike Manual", "E-Bike Charger" }));
        }

        [Test]
        public async Task AutocompleteAsync_OnAListProperty_CompletesEachValue()
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Tags, "bik");

            Assert.That(completions, Is.EqualTo(new[] { new Completion("bike", 2), new Completion("biking gear", 1), new Completion("mountain biking", 1) }));
        }

        [Test]
        public async Task GetAsync_WithAnAutocompleteOfYourOwn_ReturnsTheCompletionsWithTheProducts()
        {
            var response = await Products.GetAsync(new QueryBuilder(new Q(new ByField(nameof(Product.Tag), _tag)), new Autocomplete(nameof(Product.Name), "mountain b")));

            Assert.Multiple(() =>
            {
                Assert.That(response.Completions, Is.EqualTo(new[] { new Completion("Mountain Bike", 3) }));
                Assert.That(response.Response.Docs, Is.Not.Empty);
            });
        }

        [Test]
        public async Task GetAsync_WithAnAutocompleteOfYourOwnAndACount_ReturnsThatManyOfEachPart()
        {
            var response = await Products.GetAsync(new QueryBuilder(new Q(new ByField(nameof(Product.Tag), _tag)), new Autocomplete(nameof(Product.Name), "bik", count: 2)));

            Assert.That(response.Completions, Is.EqualTo(new[]
            {
                new Completion("Bike Helmet", 2),
                new Completion("Bike Lock", 1),
                new Completion("Mountain Bike", 3),
                new Completion("(Bike) Bell", 1)
            }));
        }

        [TestCase(@"back\", @"Back\Slash Stand")]
        [TestCase("slash", @"Back\Slash Stand")]
        [TestCase(@"mode\e", @"Mode\Extra Light")]
        [TestCase(@"MODE\E", @"Mode\Extra Light")]
        [TestCase("\U0001F6B2", "\U0001F6B2 Rental Desk")]
        [TestCase("rental", "\U0001F6B2 Rental Desk")]
        [TestCase("30", "Model 3000 Lamp")]
        public async Task AutocompleteAsync_WithBackslashesEmojiOrDigits_MatchesThemAsText(string text, string expected)
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Name, text);

            Assert.That(completions.Select(completion => completion.Text), Is.EqualTo(new[] { expected }));
        }

        [Test]
        public async Task AutocompleteAsync_WithASpaceAfterTheText_MatchesOnlyWholeWords()
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Name, "bike ");

            Assert.That(completions.Select(completion => completion.Text), Is.EqualTo(new[] { "Bike Helmet", "Bike Lock", "Bike to bike", "C++ Bike Manual", "E-Bike Charger" }));
        }

        [TestCase("bike\nhelmet")]
        [TestCase("bike\thelmet")]
        [TestCase("bike  helmet")]
        public async Task AutocompleteAsync_WithOtherSpacingThanTheValue_ReturnsNothing(string text)
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Name, text);

            Assert.That(completions, Is.Empty);
        }

        [Test]
        public async Task AutocompleteAsync_WithVeryLongText_ReturnsNothing()
        {
            var completions = await Tagged().AutocompleteAsync(product => product.Name, new string('b', 20_000));

            Assert.That(completions, Is.Empty);
        }

        [Test]
        public async Task AutocompleteAsync_WithIgnoreDefaultQueries_CountsSoftDeletedProductsToo()
        {
            var completions = await Tagged().IgnoreDefaultQueries().AutocompleteAsync(product => product.Name, "bike h");

            Assert.That(completions, Is.EqualTo(new[] { new Completion("Bike Helmet", 3) }));
        }

        [Test]
        public async Task AutocompleteAsync_OnATextProperty_ReturnsNothing()
        {
            // The stock schema's text fields aren't uninvertible, so Solr counts no values in them, without an error.
            var completions = await Tagged().AutocompleteAsync(product => product.Description, "quokka");

            Assert.That(completions, Is.Empty);
        }

        [Test]
        public async Task AutocompleteAsync_OnANumberProperty_ThrowsSolrException()
        {
            var exception = await Assert.ThrowsAsync<SolrException>(() => Tagged().AutocompleteAsync(product => product.Price, "1"));

            Assert.That(exception!.SolrMessage, Does.Contain("not supported on numeric types"));
        }

        private Product Create(string? name, double price)
        {
            return new Product { Tag = _tag, Name = name, Price = price };
        }

        private SolrQuery<string, Product> Tagged()
        {
            return Products.Where(product => product.Tag == _tag);
        }
    }
}
