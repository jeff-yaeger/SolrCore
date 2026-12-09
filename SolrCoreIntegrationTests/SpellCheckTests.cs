namespace SolrCoreIntegrationTests
{
    using System.Text;
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.SpellChecking;

    public class SpellCheckTests
    {
        private const string DictionaryField = "description_t";

        // The stock settings, with the spell checker reading the product descriptions and the /select handler running it.
        private const string SpellCheckConfig = """
            {
              "update-searchcomponent": {
                "name": "spellcheck",
                "class": "solr.SpellCheckComponent",
                "queryAnalyzerFieldType": "text_general",
                "spellchecker": {
                  "name": "default",
                  "field": "description_t",
                  "classname": "solr.DirectSolrSpellChecker",
                  "distanceMeasure": "internal",
                  "accuracy": 0.5,
                  "maxEdits": 2,
                  "minPrefix": 1,
                  "maxInspections": 5,
                  "minQueryLength": 4,
                  "maxQueryFrequency": 0.01
                }
              },
              "update-requesthandler": {
                "name": "/select",
                "class": "solr.SearchHandler",
                "defaults": { "echoParams": "explicit", "rows": 10 },
                "last-components": ["spellcheck"]
              }
            }
            """;

        private readonly string _tag = Guid.NewGuid().ToString("N");

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            await TurnOnSpellCheckAsync();

            var products = new[]
            {
                Create("Longboard", "Zebrawood longboard with quokka wheels"),
                Create("Spoon", "Zebrawood marmalade spoon"),
                Create("Kettle", "Marmalade kettle"),
                Create("Bottle", "Glass bottle"),
                Create("Axe", "Battle axe"),
                Create("Toaster", "Pumpernickel toaster")
            };
            await SolrServer.Products.AddRangeAsync(products, SolrCommit.Hard);
            await SolrServer.Products.DeleteAsync<Product>(products.Single(product => product.Name == "Toaster").Id, SolrCommit.Hard);
        }

        [Test]
        public async Task SpellCheck_WithMisspelledWords_ReturnsACorrectionThatFindsTheProducts()
        {
            var response = await Tagged().SpellCheck("zebrawod lonbgoard", product => product.Description).ToResponseAsync();

            Assert.That(response.SpellCheck.Corrections.Single(), Is.EqualTo(new SpellingCorrection("zebrawood longboard", 1)));
        }

        [Test]
        public async Task SpellCheck_WithAWordInTwoProducts_CountsBoth()
        {
            var response = await Tagged().SpellCheck("marmalate", product => product.Description).ToResponseAsync();

            var correction = response.SpellCheck.Corrections.Single();
            Assert.Multiple(() =>
            {
                Assert.That(correction.Text, Is.EqualTo("marmalade"));

                // On SolrCloud, Solr doesn't add up the hits of the shards.
                Assert.That(correction.Hits, SolrServer.IsSolrCloud ? Is.InRange(1L, 2L) : Is.InRange(2L, 2L));
            });
        }

        [Test]
        public async Task SpellCheck_WithAWordNoProductHas_SuggestsTheOtherWordsButReturnsNoCorrection()
        {
            var response = await Tagged().SpellCheck("zebrawod xylophone", product => product.Description).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.SpellCheck.Suggestions.Select(suggestion => suggestion.Word), Is.EqualTo(new[] { "zebrawod" }));
                Assert.That(response.SpellCheck.Corrections, Is.Empty);
            });
        }

        [Test]
        public async Task SpellCheck_WithAMisspelledWord_SuggestsTheWordItMeant()
        {
            var response = await Tagged().SpellCheck("marmalade kettel", product => product.Description).ToResponseAsync();

            var suggestion = response.SpellCheck.Suggestions.Single();
            Assert.Multiple(() =>
            {
                Assert.That(suggestion.Word, Is.EqualTo("kettel"));
                Assert.That(suggestion.Alternatives[0], Is.EqualTo("kettle"));
            });
        }

        [Test]
        public async Task SpellCheck_WithCorrectSpelling_ReturnsNothing()
        {
            var response = await Tagged().SpellCheck("zebrawood kettle", product => product.Description).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.SpellCheck.Suggestions, Is.Empty);
                Assert.That(response.SpellCheck.Corrections, Is.Empty);
            });
        }

        [Test]
        public async Task SpellCheck_WithCapitalsAndPunctuation_CorrectsTheWordsAndKeepsTheRest()
        {
            var response = await Tagged().SpellCheck("Zebrawod, LONBGOARD!", product => product.Description).ToResponseAsync();

            Assert.That(response.SpellCheck.Corrections.Single().Text, Is.EqualTo("zebrawood, longboard!"));
        }

        [Test]
        public async Task SpellCheck_WithTwoCorrectionsThatBothFindProducts_ReturnsBoth()
        {
            var response = await Tagged().SpellCheck(new SpellCheck("bittle", new[] { nameof(Product.Description) }, corrections: 2)).ToResponseAsync();

            Assert.That(response.SpellCheck.Corrections.Select(correction => correction.Text), Is.EquivalentTo(new[] { "bottle", "battle" }));
        }

        [Test]
        public async Task SpellCheck_WhenTheCorrectionOnlyFindsASoftDeletedProduct_LeavesTheCorrectionOut()
        {
            var response = await Tagged().SpellCheck("pumpernickle", product => product.Description).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.SpellCheck.Suggestions.Single().Alternatives, Does.Contain("pumpernickel"));
                Assert.That(response.SpellCheck.Corrections, Is.Empty);
            });
        }

        [Test]
        public async Task SpellCheck_WithAWhereThatLeavesOutTheProducts_LeavesTheCorrectionOut()
        {
            var response = await Tagged().Where(product => product.Name == "Nothing").SpellCheck("zebrawod", product => product.Description).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.SpellCheck.Suggestions, Is.Not.Empty);
                Assert.That(response.SpellCheck.Corrections, Is.Empty);
            });
        }

        [Test]
        public async Task SpellCheck_WithQueryBuilder_ReturnsTheCorrection()
        {
            var query = new QueryBuilder(
                new FQ(new ByField(nameof(Product.Tag), _tag)),
                new SpellCheck("zebrawod", new[] { nameof(Product.Description) }));

            var response = await SolrServer.Products.GetAsync(query);

            Assert.That(response.SpellCheck.Corrections.Single().Text, Is.EqualTo("zebrawood"));
        }

        [Test]
        public async Task SpellCheck_WithEmptyText_ReturnsNothing()
        {
            var response = await Tagged().SpellCheck(string.Empty, product => product.Description).ToResponseAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.SpellCheck.Suggestions, Is.Empty);
                Assert.That(response.SpellCheck.Corrections, Is.Empty);
            });
        }

        private static async Task TurnOnSpellCheckAsync()
        {
            using var client = new HttpClient { BaseAddress = SolrServer.Address };
            var configPath = $"solr/{SolrServer.CoreName}/config";
            var component = await client.GetStringAsync($"{configPath}/searchComponent?componentName=spellcheck");
            var handler = await client.GetStringAsync($"{configPath}/requestHandler?componentName=/select");
            if (component.Contains($"\"field\":\"{DictionaryField}\"") && handler.Contains("\"last-components\""))
            {
                return;
            }

            using var content = new StringContent(SpellCheckConfig, Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(configPath, content);
            var responseText = await response.Content.ReadAsStringAsync();
            Assert.That(response.IsSuccessStatusCode && !responseText.Contains("errorMessages"), Is.True, responseText);

            // On SolrCloud, each replica picks up the change on its own, so wait until a search returns spell check results.
            var probe = $"solr/{SolrServer.CoreName}/select?q=*:*&rows=0&spellcheck=true&spellcheck.q=zebrawod";
            var stopAt = DateTime.UtcNow.AddSeconds(30);
            while (!(await client.GetStringAsync(probe)).Contains("\"spellcheck\"") && DateTime.UtcNow < stopAt)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500));
            }
        }

        private Product Create(string name, string description)
        {
            return new Product { Tag = _tag, Name = name, Description = description };
        }

        private SolrQuery<string, Product> Tagged()
        {
            return SolrServer.Products.Where(product => product.Tag == _tag);
        }
    }
}
