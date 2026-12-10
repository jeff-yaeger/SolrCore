namespace SolrCoreIntegrationTests
{
    using System.Net;
    using System.Text;
    using Models;
    using SolrCore;
    using SolrCore.Autocompletion;
    using SolrCore.Models;
    using SolrCore.Repository;

    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class SuggestTests
    {
        private const string ActiveSuggester = "active";
        private const string UnbuiltSuggester = "unbuilt";
        private const string ComponentMarker = "\"indexPath\":\"suggest_unbuilt\"";

        // The default suggester reads the product names, weighs them by quantity, returns the id with each, and keeps the tag so each fixture can suggest only its own products.
        // The active one is set up the way the README shows for leaving out soft-deleted documents. No test builds the unbuilt one.
        private const string SuggesterSettings = """
            {
              "name": "suggest",
              "class": "solr.SuggestComponent",
              "suggester": [{
                "name": "default",
                "lookupImpl": "AnalyzingInfixLookupFactory",
                "dictionaryImpl": "DocumentDictionaryFactory",
                "field": "name_s",
                "weightField": "quantity_i",
                "payloadField": "id",
                "contextField": "tag_s",
                "suggestAnalyzerFieldType": "text_general",
                "highlight": "false",
                "buildOnCommit": "false",
                "buildOnStartup": "false"
              },
              {
                "name": "active",
                "lookupImpl": "AnalyzingInfixLookupFactory",
                "indexPath": "suggest_active",
                "dictionaryImpl": "DocumentDictionaryFactory",
                "field": "name_s",
                "weightField": "quantity_i",
                "contextField": "active_s",
                "suggestAnalyzerFieldType": "text_general",
                "highlight": "false",
                "buildOnCommit": "false",
                "buildOnStartup": "false"
              },
              {
                "name": "unbuilt",
                "lookupImpl": "AnalyzingInfixLookupFactory",
                "indexPath": "suggest_unbuilt",
                "dictionaryImpl": "DocumentDictionaryFactory",
                "field": "name_s",
                "suggestAnalyzerFieldType": "text_general",
                "buildOnCommit": "false",
                "buildOnStartup": "false"
              }]
            }
            """;

        private const string CopyActiveField = """{ "add-copy-field": { "source": "active_b", "dest": "active_s" } }""";

        private const string HandlerSettings = """
            {
              "name": "/suggest",
              "class": "solr.SearchHandler",
              "startup": "lazy",
              "defaults": { "suggest": "true", "suggest.count": 10 },
              "components": ["suggest"]
            }
            """;

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private readonly bool _useJsonContext;
        private List<Product> _products = null!;

        public SuggestTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        private ISolrRepository<string, Product> Products => SolrServer.GetProducts(_useJsonContext);

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            await AddSuggesterAsync();

            _products = new List<Product>
            {
                Create("Mountain Bike", 9),
                Create("Bike Helmet", 5),
                Create("Bike Lock", 1),
                Create("Red Bike Bell", null),
                Create("Kettle", 7),
                Create($"Quokka{_tag} Stand", 4),
                Create($"Zzdup{_tag} Lamp", 5),
                Create($"Zzdup{_tag} Lamp", 3),
                Create($"Zzdup{_tag} Lamp", 2),
                Create($"Zzdup{_tag} Lantern", 2),
                Create($"Zzdup{_tag} Lampshade", 1),
                Create("Électrique Pump", 6),
                Create("C++ Guide", 1)
            };
            var deleted = new[] { Create("Bike Rack", 3), Create($"Quokka{_tag} Rack", 2) };
            await SolrServer.Products.AddRangeAsync(_products.Concat(deleted), SolrCommit.Hard);

            // A soft delete is an atomic update of the active field, so this is what DeleteAsync sends, without the test interceptor's change to the name.
            foreach (var product in deleted)
            {
                await SolrServer.Products.UpdateAsync(new ProductUpdate { Id = product.Id, Active = new Set(false) }, SolrCommit.Hard);
            }

            _products.AddRange(deleted);
            await Products.BuildSuggesterAsync();
            await Products.BuildSuggesterAsync(ActiveSuggester);
        }

        [Test]
        public async Task SuggestAsync_WithTheStartOfAnyWord_SuggestsTheNamesHighestWeightFirst()
        {
            var suggestions = await Products.SuggestAsync("bik", contextFilter: _tag);

            // The suggester reads every document in the core, so it suggests the soft-deleted Bike Rack too.
            Assert.That(suggestions, Is.EqualTo(new[]
            {
                Expected("Mountain Bike", 9),
                Expected("Bike Helmet", 5),
                Expected("Bike Rack", 3),
                Expected("Bike Lock", 1),
                Expected("Red Bike Bell", 0)
            }));
        }

        [Test]
        public async Task SuggestAsync_WithTheSoftDeleteFieldAsTheContext_LeavesOutSoftDeletedProducts()
        {
            var text = $"quokka{_tag}";

            var active = await Products.SuggestAsync(text, dictionary: ActiveSuggester, contextFilter: "true");
            var all = await Products.SuggestAsync(text, dictionary: ActiveSuggester);

            Assert.Multiple(() =>
            {
                Assert.That(active, Is.EqualTo(new[] { new Suggestion($"Quokka{_tag} Stand", 4, string.Empty) }));
                Assert.That(all.Select(suggestion => suggestion.Text), Is.EqualTo(new[] { $"Quokka{_tag} Stand", $"Quokka{_tag} Rack" }));
            });
        }

        [Test]
        public async Task SuggestAsync_WithProductsWithTheSameName_ReturnsTheNameOnceAndStillFillsTheCount()
        {
            var suggestions = await Products.SuggestAsync($"zzdup{_tag}", count: 2, dictionary: ActiveSuggester, contextFilter: "true");

            Assert.That(suggestions, Is.EqualTo(new[] { new Suggestion($"Zzdup{_tag} Lamp", 5, string.Empty), new Suggestion($"Zzdup{_tag} Lantern", 2, string.Empty) }));
        }

        [Test]
        public async Task SuggestAsync_WithProductsWithTheSameNameAndTheirIdsAsPayloads_ReturnsEachProduct()
        {
            var suggestions = await Products.SuggestAsync($"zzdup{_tag}", contextFilter: _tag);

            var lampIds = _products.Where(product => product.Name == $"Zzdup{_tag} Lamp").Select(product => product.Id);
            Assert.Multiple(() =>
            {
                Assert.That(suggestions, Has.Count.EqualTo(5));
                Assert.That(suggestions.Where(suggestion => suggestion.Text == $"Zzdup{_tag} Lamp").Select(suggestion => suggestion.Payload), Is.EquivalentTo(lampIds));
            });
        }

        [TestCase("c++")]
        [TestCase("C++ gui")]
        [TestCase("(c")]
        [TestCase("\"c")]
        [TestCase("c*")]
        public async Task SuggestAsync_WithSymbolsAroundTheWords_IgnoresTheSymbols(string text)
        {
            var suggestions = await Products.SuggestAsync(text, contextFilter: _tag);

            Assert.That(suggestions.Select(suggestion => suggestion.Text), Is.EqualTo(new[] { "C++ Guide" }));
        }

        [TestCase("c AND")]
        [TestCase("c OR guide")]
        [TestCase("title:c")]
        public async Task SuggestAsync_WithQuerySyntax_ReadsItAsWords(string text)
        {
            var suggestions = await Products.SuggestAsync(text, contextFilter: _tag);

            Assert.That(suggestions, Is.Empty);
        }

        [TestCase("*")]
        [TestCase("\\")]
        [TestCase("++")]
        [TestCase("...")]
        public async Task SuggestAsync_WithTextWithoutAnyWord_ReturnsNothing(string text)
        {
            var suggestions = await Products.SuggestAsync(text, contextFilter: _tag);

            Assert.That(suggestions, Is.Empty);
        }

        [TestCase("élec")]
        [TestCase("ÉLEC")]
        public async Task SuggestAsync_WithAccentedLetters_IgnoresTheirCase(string text)
        {
            var suggestions = await Products.SuggestAsync(text, contextFilter: _tag);

            Assert.That(suggestions.Select(suggestion => suggestion.Text), Is.EqualTo(new[] { "Électrique Pump" }));
        }

        [Test]
        public async Task SuggestAsync_WithACount_ReturnsThatMany()
        {
            var suggestions = await Products.SuggestAsync("bik", count: 2, contextFilter: _tag);

            Assert.That(suggestions.Select(suggestion => suggestion.Text), Is.EqualTo(new[] { "Mountain Bike", "Bike Helmet" }));
        }

        [TestCase("BIKE HEL")]
        [TestCase("helmet bi")]
        public async Task SuggestAsync_WithSeveralWords_SuggestsNamesWithEachWord(string text)
        {
            var suggestions = await Products.SuggestAsync(text, contextFilter: _tag);

            Assert.That(suggestions.Select(suggestion => suggestion.Text), Is.EqualTo(new[] { "Bike Helmet" }));
        }

        [Test]
        public async Task SuggestAsync_WithAContextFilterNoProductHas_ReturnsNothing()
        {
            var suggestions = await Products.SuggestAsync("bik", contextFilter: Guid.NewGuid().ToString("N"));

            Assert.That(suggestions, Is.Empty);
        }

        [Test]
        public async Task SuggestAsync_WithoutAContextFilter_SuggestsFromEveryProductInTheCore()
        {
            var suggestions = await Products.SuggestAsync("kettl", count: 50);

            Assert.That(suggestions.Select(suggestion => suggestion.Payload), Does.Contain(_products.Single(product => product.Name == "Kettle").Id));
        }

        [Test]
        public async Task SuggestAsync_AfterAddingAProduct_SuggestsItOnlyOnceTheSuggesterIsBuilt()
        {
            var tag = Guid.NewGuid().ToString("N");
            await SolrServer.Products.AddAsync(new Product { Tag = tag, Name = "Bike Pump", Quantity = 2 }, SolrCommit.Hard);

            var beforeBuild = await Products.SuggestAsync("pump", contextFilter: tag);
            await Products.BuildSuggesterAsync();
            var afterBuild = await Products.SuggestAsync("pump", contextFilter: tag);

            Assert.Multiple(() =>
            {
                Assert.That(beforeBuild, Is.Empty);
                Assert.That(afterBuild.Select(suggestion => suggestion.Text), Is.EqualTo(new[] { "Bike Pump" }));
            });
        }

        [Test]
        public async Task SuggestAsync_WithASuggesterNotInTheConfig_ThrowsSolrExceptionWithSolrsMessage()
        {
            var exception = await Assert.ThrowsAsync<SolrException>(() => Products.SuggestAsync("bik", dictionary: "missing"));

            Assert.That(exception!.SolrMessage, Does.Contain("missing"));
        }

        [Test]
        public async Task SuggestAsync_BeforeTheSuggesterIsBuilt_SaysToBuildIt()
        {
            var exception = await Assert.ThrowsAsync<SolrException>(() => Products.SuggestAsync("bik", dictionary: UnbuiltSuggester));

            Assert.That(exception!.SolrMessage, Does.Contain("suggester was not built").And.Contain("BuildSuggesterAsync"));
        }

        [Test]
        public async Task SuggestAsync_OnACoreWithoutASuggestHandler_SaysHowToAddOne()
        {
            var exception = await Assert.ThrowsAsync<SolrException>(() => SolrServer.ArchivedProducts.SuggestAsync("bik"));

            Assert.Multiple(() =>
            {
                Assert.That(exception!.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
                Assert.That(exception.SolrMessage, Does.Contain("no /suggest handler"));
            });
        }

        private static async Task AddSuggesterAsync()
        {
            using var client = new HttpClient { BaseAddress = SolrServer.Address };
            var configPath = $"solr/{SolrServer.CoreName}/config";
            var copyFields = await client.GetStringAsync($"solr/{SolrServer.CoreName}/schema/copyfields?source.fl=active_b");
            if (!copyFields.Contains("\"active_s\""))
            {
                using var copyContent = new StringContent(CopyActiveField, Encoding.UTF8, "application/json");
                using var copyResponse = await client.PostAsync($"solr/{SolrServer.CoreName}/schema", copyContent);
                Assert.That(copyResponse.IsSuccessStatusCode, Is.True, await copyResponse.Content.ReadAsStringAsync());
            }

            // Solr answers a request for a component that isn't in the config with an error, so that tells whether to add it or update it.
            using var component = await client.GetAsync($"{configPath}/searchComponent?componentName=suggest");
            using var handler = await client.GetAsync($"{configPath}/requestHandler?componentName=/suggest");
            var componentText = await component.Content.ReadAsStringAsync();
            if (component.IsSuccessStatusCode && componentText.Contains(ComponentMarker) && handler.IsSuccessStatusCode)
            {
                return;
            }

            var componentCommand = component.IsSuccessStatusCode ? "update-searchcomponent" : "add-searchcomponent";
            var handlerCommand = handler.IsSuccessStatusCode ? "update-requesthandler" : "add-requesthandler";
            var config = $"{{\"{componentCommand}\":{SuggesterSettings},\"{handlerCommand}\":{HandlerSettings}}}";
            using var content = new StringContent(config, Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(configPath, content);
            var responseText = await response.Content.ReadAsStringAsync();
            Assert.That(response.IsSuccessStatusCode && !responseText.Contains("errorMessages"), Is.True, responseText);

            // On SolrCloud, each replica picks up the change on its own, so wait until every shard has the handler.
            var stopAt = DateTime.UtcNow.AddSeconds(30);
            while (DateTime.UtcNow < stopAt)
            {
                using var probe = await client.GetAsync($"solr/{SolrServer.CoreName}/suggest?suggest.q=probe&suggest.build=true");
                if (probe.IsSuccessStatusCode)
                {
                    return;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(500));
            }
        }

        private Suggestion Expected(string name, long weight)
        {
            return new Suggestion(name, weight, _products.Single(product => product.Name == name).Id);
        }

        private Product Create(string name, int? quantity)
        {
            return new Product { Tag = _tag, Name = name, Quantity = quantity };
        }
    }
}
