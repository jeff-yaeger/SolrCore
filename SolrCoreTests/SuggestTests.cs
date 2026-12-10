namespace SolrCoreTests
{
    using System.Net;
    using Fakes;
    using Microsoft.Extensions.DependencyInjection;
    using Models;
    using SolrCore;
    using SolrCore.Autocompletion;
    using SolrCore.Connection;
    using SolrCore.Interceptors;
    using SolrCore.Repository;
    using SolrCore.Serializer;

    public class SuggestTests
    {
        private const string SuggestResponse =
            "{\"responseHeader\":{\"status\":0},\"suggest\":{\"default\":{\"bik\":{\"numFound\":3,\"suggestions\":["
            + "{\"term\":\"Mountain Bike\",\"weight\":9,\"payload\":\"42\"},{\"term\":\"Bike Lock\",\"weight\":5,\"payload\":\"\"},{\"term\":\"Bike <Helmet>\",\"weight\":2,\"payload\":\"\"}]}}}}";

        private RecordingHttpMessageHandler _handler = null!;
        private ServiceProvider _provider = null!;
        private ISolrRepository<string, CatalogItem> _items = null!;

        [SetUp]
        public void Setup()
        {
            _handler = new RecordingHttpMessageHandler { ResponseContent = SuggestResponse };
            var services = new ServiceCollection();
            var solr = services.AddSolrCore(options => options.BaseAddress = new Uri("http://solr:8983/")).AddSolrRepository<string, CatalogItem>("items");
            solr.HttpClient.ConfigurePrimaryHttpMessageHandler(() => _handler);
            _provider = services.BuildServiceProvider();
            _items = _provider.GetRequiredService<ISolrRepository<string, CatalogItem>>();
        }

        [TearDown]
        public void TearDown()
        {
            _provider.Dispose();
            _handler.Dispose();
        }

        [Test]
        public async Task SuggestAsync_WhenCalled_AsksTheSuggestHandlerAndReadsTheSuggestions()
        {
            var suggestions = await _items.SuggestAsync("bik", count: 3);

            var request = _handler.Requests.Single();
            Assert.Multiple(() =>
            {
                Assert.That(request.Uri.AbsolutePath, Is.EqualTo("/solr/items/suggest"));
                Assert.That(ReadParameters(request), Is.EqualTo("suggest=true&suggest.q=bik&suggest.count=15"));
                Assert.That(suggestions, Is.EqualTo(new[]
                {
                    new Suggestion("Mountain Bike", 9, "42"),
                    new Suggestion("Bike Lock", 5, string.Empty),
                    new Suggestion("Bike <Helmet>", 2, string.Empty)
                }));
            });
        }

        [Test]
        public async Task SuggestAsync_WithADictionaryAndAContextFilter_SendsBoth()
        {
            await _items.SuggestAsync("bik & lock", dictionary: "names", contextFilter: "true");

            Assert.That(ReadParameters(_handler.Requests.Single()), Is.EqualTo("suggest=true&suggest.q=bik & lock&suggest.dictionary=names&suggest.count=50&suggest.cfq=true"));
        }

        [Test]
        public async Task SuggestAsync_WithMoreSuggestionsThanTheCount_ReturnsThatMany()
        {
            var suggestions = await _items.SuggestAsync("bik", count: 2);

            Assert.That(suggestions.Select(suggestion => suggestion.Text), Is.EqualTo(new[] { "Mountain Bike", "Bike Lock" }));
        }

        [Test]
        public async Task SuggestAsync_WithSeveralDictionaries_ReturnsEachSuggestionOnce()
        {
            _handler.ResponseContent =
                "{\"suggest\":{\"names\":{\"bik\":{\"numFound\":2,\"suggestions\":[{\"term\":\"Bike\",\"weight\":3,\"payload\":\"\"},{\"term\":\"Bike Lock\",\"weight\":1,\"payload\":\"\"}]}},"
                + "\"tags\":{\"bik\":{\"numFound\":2,\"suggestions\":[{\"term\":\"Bike\",\"weight\":7,\"payload\":\"\"},{\"term\":\"Biking\",\"weight\":2}]}}}}";

            var suggestions = await _items.SuggestAsync("bik");

            Assert.That(suggestions, Is.EqualTo(new[] { new Suggestion("Bike", 3, string.Empty), new Suggestion("Bike Lock", 1, string.Empty), new Suggestion("Biking", 2, string.Empty) }));
        }

        [Test]
        public async Task SuggestAsync_WithDocumentsWithTheSameText_ReturnsTheTextOnceAndFillsTheCount()
        {
            _handler.ResponseContent =
                "{\"suggest\":{\"default\":{\"lam\":{\"numFound\":5,\"suggestions\":[{\"term\":\"Lamp\",\"weight\":5,\"payload\":\"\"},{\"term\":\"Lamp\",\"weight\":3,\"payload\":\"\"},"
                + "{\"term\":\"Lamp\",\"weight\":2,\"payload\":\"\"},{\"term\":\"Lantern\",\"weight\":2,\"payload\":\"\"},{\"term\":\"Lampshade\",\"weight\":1,\"payload\":\"\"}]}}}}";

            var suggestions = await _items.SuggestAsync("lam", count: 2);

            Assert.That(suggestions, Is.EqualTo(new[] { new Suggestion("Lamp", 5, string.Empty), new Suggestion("Lantern", 2, string.Empty) }));
        }

        [Test]
        public async Task SuggestAsync_WithDocumentsWithTheSameTextAndDifferentPayloads_ReturnsEach()
        {
            _handler.ResponseContent =
                "{\"suggest\":{\"default\":{\"lam\":{\"numFound\":2,\"suggestions\":[{\"term\":\"Lamp\",\"weight\":5,\"payload\":\"1\"},{\"term\":\"Lamp\",\"weight\":3,\"payload\":\"2\"}]}}}}";

            var suggestions = await _items.SuggestAsync("lam");

            Assert.That(suggestions, Is.EqualTo(new[] { new Suggestion("Lamp", 5, "1"), new Suggestion("Lamp", 3, "2") }));
        }

        [Test]
        public async Task SuggestAsync_WithTheLargestCount_AsksSolrForTheLargestNumber()
        {
            _handler.ResponseContent = "{\"suggest\":{}}";

            await _items.SuggestAsync("bik", count: int.MaxValue);

            Assert.That(ReadParameters(_handler.Requests.Single()), Does.EndWith($"&suggest.count={int.MaxValue}"));
        }

        [TestCase("")]
        [TestCase("  ")]
        public async Task SuggestAsync_WithAnEmptyContextFilter_SendsNoContextFilter(string contextFilter)
        {
            await _items.SuggestAsync("bik", contextFilter: contextFilter);

            Assert.That(ReadParameters(_handler.Requests.Single()), Does.Not.Contain("suggest.cfq"));
        }

        [Test]
        public async Task SuggestAsync_WithResultsWrittenAsPairs_ReadsThemTheSameWay()
        {
            _handler.ResponseContent = "{\"suggest\":[[\"default\",[[\"bik\",{\"numFound\":1,\"suggestions\":[{\"term\":\"Bike\",\"weight\":3,\"payload\":\"\"}]}]]]]}";

            var suggestions = await _items.SuggestAsync("bik");

            Assert.That(suggestions, Is.EqualTo(new[] { new Suggestion("Bike", 3, string.Empty) }));
        }

        [Test]
        public async Task SuggestAsync_WithResultsWrittenAsAFlatList_ReadsThemTheSameWay()
        {
            _handler.ResponseContent = "{\"suggest\":[\"default\",[\"bik\",{\"numFound\":1,\"suggestions\":[{\"term\":\"Bike\",\"weight\":3,\"payload\":\"\"}]}]]}";

            var suggestions = await _items.SuggestAsync("bik");

            Assert.That(suggestions, Is.EqualTo(new[] { new Suggestion("Bike", 3, string.Empty) }));
        }

        [TestCase("{\"responseHeader\":{\"status\":0}}")]
        [TestCase("{\"suggest\":{\"default\":{\"bik\":{\"numFound\":0,\"suggestions\":[]}}}}")]
        public async Task SuggestAsync_WithoutSuggestions_ReturnsAnEmptyList(string response)
        {
            _handler.ResponseContent = response;

            var suggestions = await _items.SuggestAsync("bik");

            Assert.That(suggestions, Is.Empty);
        }

        [TestCase("")]
        [TestCase("  ")]
        [TestCase("...")]
        [TestCase("++ $ % \\")]
        public async Task SuggestAsync_WithTextWithoutAnyWord_ReturnsNothingWithoutAskingSolr(string text)
        {
            var suggestions = await _items.SuggestAsync(text);

            Assert.Multiple(() =>
            {
                Assert.That(suggestions, Is.Empty);
                Assert.That(_handler.Requests, Is.Empty);
            });
        }

        [TestCase("\U0001F6B2")]
        [TestCase("\u00a9")]
        [TestCase("\u65e5")]
        [TestCase("7")]
        [TestCase("x\u0301")]
        public async Task SuggestAsync_WithAnEmojiOrALetterOrDigitInAnyLanguage_AsksSolr(string text)
        {
            _handler.ResponseContent = "{\"suggest\":{}}";

            await _items.SuggestAsync(text);

            Assert.That(_handler.Requests, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task SuggestAsync_WithACountThatIsntPositive_ThrowsArgumentOutOfRangeException()
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _items.SuggestAsync("bik", count: 0));
        }

        [Test]
        public async Task SuggestAsync_WhenTheSuggesterIsntBuilt_SaysHowToBuildIt()
        {
            _handler.StatusCode = HttpStatusCode.InternalServerError;
            _handler.ResponseContent = "{\"error\":{\"msg\":\"java.lang.IllegalStateException: suggester was not built\",\"code\":500}}";

            var exception = await Assert.ThrowsAsync<SolrException>(() => _items.SuggestAsync("bik"));

            Assert.Multiple(() =>
            {
                Assert.That(exception!.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
                Assert.That(exception.RequestPath, Is.EqualTo("solr/items/suggest"));
                Assert.That(exception.SolrMessage, Does.StartWith("java.lang.IllegalStateException: suggester was not built. Build it with BuildSuggesterAsync"));
            });
        }

        [Test]
        public async Task SuggestAsync_WhenTheCoreHasNoSuggestHandler_SaysHowToAddOne()
        {
            _handler.StatusCode = HttpStatusCode.NotFound;
            _handler.ResponseContent = "<html><head><title>Error 404 Not Found</title></head><body>Not Found</body></html>";

            var exception = await Assert.ThrowsAsync<SolrException>(() => _items.SuggestAsync("bik"));

            Assert.Multiple(() =>
            {
                Assert.That(exception!.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
                Assert.That(exception.SolrMessage, Does.StartWith("Error 404 Not Found").And.Contain("it has no /suggest handler. The Autocomplete section of SolrCore's README"));
            });
        }

        [Test]
        public async Task SuggestAsync_WhenSolrFailsForAnotherReason_KeepsSolrsMessage()
        {
            _handler.StatusCode = HttpStatusCode.BadRequest;
            _handler.ResponseContent = "{\"error\":{\"msg\":\"No suggester named names was configured\",\"code\":400}}";

            var exception = await Assert.ThrowsAsync<SolrException>(() => _items.SuggestAsync("bik", dictionary: "names"));

            Assert.That(exception!.SolrMessage, Is.EqualTo("No suggester named names was configured"));
        }

        [Test]
        public async Task BuildSuggesterAsync_WhenTheCoreHasNoSuggestHandler_SaysHowToAddOne()
        {
            _handler.StatusCode = HttpStatusCode.NotFound;
            _handler.ResponseContent = "<html><head><title>Error 404 Not Found</title></head><body>Not Found</body></html>";

            var exception = await Assert.ThrowsAsync<SolrException>(() => _items.BuildSuggesterAsync());

            Assert.That(exception!.SolrMessage, Does.Contain("it has no /suggest handler"));
        }

        [Test]
        public async Task SuggestAsync_WhenTheSuggesterIsntBuiltOnSolrCloud_SaysHowToBuildIt()
        {
            _handler.StatusCode = HttpStatusCode.InternalServerError;
            _handler.ResponseContent = "{\"error\":{\"msg\":\"Error from server at http://10.0.0.2:8983/solr/items_shard1_replica_n2/suggest: suggester was not built\",\"code\":500}}";

            var exception = await Assert.ThrowsAsync<SolrException>(() => _items.SuggestAsync("bik"));

            Assert.That(exception!.SolrMessage, Does.EndWith("suggester was not built. Build it with BuildSuggesterAsync after adding documents, or set buildOnStartup or buildOnCommit in its config."));
        }

        [Test]
        public async Task BuildSuggesterAsync_WhenCalled_AsksTheSuggestHandlerToBuildWithText()
        {
            await _items.BuildSuggesterAsync("names");

            var request = _handler.Requests.Single();
            Assert.Multiple(() =>
            {
                Assert.That(request.Uri.AbsolutePath, Is.EqualTo("/solr/items/suggest"));
                Assert.That(ReadParameters(request), Is.EqualTo("suggest=true&suggest.q=build&suggest.dictionary=names&suggest.build=true"));
            });
        }

        [Test]
        public async Task SuggestAsync_WhenSolr10CloudSaysTheSuggesterWasNotBuilt_SaysToBuildIt()
        {
            _handler.StatusCode = HttpStatusCode.InternalServerError;
            _handler.ResponseContent = """
                {"error":{"errorClass":"org.apache.solr.client.solrj.RemoteSolrException",
                  "msg":"Error from server at http://172.29.0.3:8983/solr/items_shard1_replica_n2/suggest",
                  "details":[{"remoteHost":"http://172.29.0.3:8983/solr/items_shard1_replica_n2/suggest",
                   "remoteError":{"errorClass":"java.lang.IllegalStateException","msg":"suggester was not built"}}],
                  "code":500}}
                """;

            var exception = await Assert.ThrowsAsync<SolrException>(() => _items.SuggestAsync("bik"));

            Assert.That(exception?.SolrMessage, Does.Contain("BuildSuggesterAsync"));
        }

        [Test]
        public async Task QueryAsync_OnAConnectionWithoutHandlers_SendsSearchesToSelect()
        {
            ISolrConnection connection = new FakeSolrConnection { QueryResponse = "{\"response\":{}}" };

            var response = await connection.QueryAsync(new[] { new KeyValuePair<string, string>("q", "*:*") }, "items", "select");

            Assert.Multiple(() =>
            {
                Assert.That(response, Is.EqualTo("{\"response\":{}}"));
                Assert.That(((FakeSolrConnection)connection).Queried.Single().Single().Value, Is.EqualTo("*:*"));
            });
        }

        [Test]
        public async Task SuggestAsync_OnAConnectionWithoutHandlers_ThrowsNotSupportedException()
        {
            var repository = new SolrRepository<string, CatalogItem>(new SolrRepositoryOptions { CoreName = "items" }, new FakeSolrConnection(), new SolrSerializer(), new DoNothingSolrWriteInterceptor());

            var exception = await Assert.ThrowsAsync<NotSupportedException>(() => repository.SuggestAsync("bik"));

            Assert.That(exception!.Message, Does.Contain("FakeSolrConnection only sends searches to Solr's select handler"));
        }

        private static string ReadParameters(RecordedRequest request)
        {
            return Uri.UnescapeDataString(request.Content.Replace('+', ' '));
        }
    }
}
