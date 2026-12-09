namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    // Each value is saved as a product name, then looked up every way SolrCore can send it. Only that product should come back.
    public class QueryValueEscapingTests
    {
        private static readonly string[] Values =
        {
            "AND", "OR", "NOT", "TO", "and", "a AND b", "a OR b", "NOT a", "[a TO b]", "{a TO b}", "a TO b",
            "&&", "||", "!", "-", "+", "-a", "+a", "a-b", "a+b", "~", "a~", "a~2", "^", "a^2", "?", "*", "a*", "*a", "a?b",
            "/", "/a/", "a/b", "\\", "\\\\", "a\\", "\"", "\"a\"", "'", "a'b", "''", ":", "a:b", "::", "(", ")", "()", "(a)",
            "{", "}", "[", "]", "{}", "[]", "a b", " a", "a ", "a  b", "a\tb", "a\nb", "a\r\nb", "a b", "a b",
            "Café", "naïve", "日本語", "🚲", "a🚲b", "مرحبا", "ÅÄÖ", "ß", "İ", "́e", "é", "#", "%", "%20", "&", "a&b", "=", "a=b",
            "?q=*:*", "$", "$a", "{!lucene}a", "{!term f=name_s}a", "_query_:a", "*:*", "a:*", "\u0000",
            "null", "true", "false", "0", "-0", "1e5", "NaN", "Infinity", "2026-01-01T00:00:00Z", "NOW", "NOW-1DAY", ",", ";", "a,b", "<b>", "&amp;",
            new string('x', 300)
        };

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private readonly Dictionary<string, string> _ids = new();
        private readonly List<string> _rejected = new();

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            foreach (var value in Values.Distinct())
            {
                var product = new Product { Tag = _tag, Name = value, Description = value };
                try
                {
                    await SolrServer.Products.AddAsync(product, SolrCommit.None);
                    _ids[value] = product.Id;
                }
                catch (SolrException)
                {
                    _rejected.Add(value);
                }
            }

            using var client = new HttpClient { BaseAddress = SolrServer.Address };
            using var commit = await client.GetAsync($"solr/{SolrServer.CoreName}/update?commit=true");
            commit.EnsureSuccessStatusCode();
        }

        [Test]
        public void Add_WithEveryValue_IsAcceptedBySolr()
        {
            Assert.That(_rejected.Select(Describe), Is.Empty);
        }

        [TestCaseSource(nameof(ValueCases))]
        public async Task Lookups_WithAnOddValue_FindOnlyThatProduct(string value)
        {
            if (!_ids.TryGetValue(value, out var id))
            {
                Assert.Ignore("Solr rejected this value when it was saved.");
            }

            var equal = await Tagged().Where(product => product.Name == value).ToListAsync();
            var notEqualCount = await Tagged().Where(product => product.Name != value).CountAsync();
            var contained = await Tagged().Where(product => new[] { value, "unused" }.Contains(product.Name)).ToListAsync();
            var startsWith = await Tagged().Where(product => product.Name!.StartsWith(value)).ToListAsync();
            var searched = await Tagged().Search(product => product.Name == value).ToListAsync();
            var byField = await SolrServer.Products.GetAsync(new QueryBuilder(new Q(new ByField(nameof(Product.Name), value)), new FQ(new ByField(nameof(Product.Tag), _tag))));
            var byQuotedField = await SolrServer.Products.GetAsync(new QueryBuilder(new Q(new SameOperatorQuery(new ByField(nameof(Product.Name), value))), new FQ(new ByField(nameof(Product.Tag), _tag))));
            var readBack = await Tagged().Where(product => product.Id == id).FirstOrDefaultAsync();
            var expectedStartsWith = _ids.Keys.Where(name => name.StartsWith(value, StringComparison.Ordinal)).Select(name => _ids[name]);

            Assert.Multiple(() =>
            {
                Assert.That(equal.Select(product => product.Id), Is.EqualTo(new[] { id }), "==");
                Assert.That(notEqualCount, Is.EqualTo(_ids.Count - 1), "!=");
                Assert.That(contained.Select(product => product.Id), Is.EqualTo(new[] { id }), "Contains");
                Assert.That(startsWith.Select(product => product.Id), Is.EquivalentTo(expectedStartsWith), "StartsWith");
                Assert.That(searched.Select(product => product.Id), Is.EqualTo(new[] { id }), "Search");
                Assert.That(byField.Response.Docs.Select(product => product.Id), Is.EqualTo(new[] { id }), "ByField");
                Assert.That(byQuotedField.Response.Docs.Select(product => product.Id), Is.EqualTo(new[] { id }), "quoted ByField");
                Assert.That(readBack?.Name, Is.EqualTo(value), "read back");
                Assert.That(readBack?.Description, Is.EqualTo(value), "text field read back");
            });
        }

        private static IEnumerable<TestCaseData> ValueCases()
        {
            return Values.Distinct().Select((value, index) => new TestCaseData(value).SetArgDisplayNames($"{index}: {Describe(value)}"));
        }

        private static string Describe(string value)
        {
            var shown = string.Concat(value.Take(40).Select(character => char.IsControl(character) || char.IsWhiteSpace(character) ? $"\\u{(int)character:X4}" : character.ToString()));
            return value.Length > 40 ? shown + "..." : shown;
        }

        private SolrQuery<string, Product> Tagged()
        {
            return SolrServer.Products.Where(product => product.Tag == _tag).Take(100);
        }
    }
}
