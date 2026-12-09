namespace SolrCoreTests
{
    using System.Globalization;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    public class QueryValueTests
    {
        private CultureInfo _originalCulture = null!;

        [SetUp]
        public void Setup()
        {
            _originalCulture = CultureInfo.CurrentCulture;
        }

        [TearDown]
        public void TearDown()
        {
            CultureInfo.CurrentCulture = _originalCulture;
        }

        [Test]
        public void Escape_WhenValueHasSpecialCharacters_EscapesEachOne()
        {
            var result = QueryValue.Escape("a+b (c) \"d\": e/f*?");

            Assert.That(result, Is.EqualTo(@"a\+b\ \(c\)\ \""d\""\:\ e\/f\*\?"));
        }

        [Test]
        public void Escape_WhenValueTriesToAddAQuery_KeepsItAsOneTerm()
        {
            var result = QueryValue.Escape("x OR *:*");

            Assert.That(result, Is.EqualTo(@"x\ OR\ \*\:\*"));
        }

        [TestCase("AND", @"\AND")]
        [TestCase("OR", @"\OR")]
        [TestCase("NOT", @"\NOT")]
        [TestCase("and", "and")]
        [TestCase("ANDY", "ANDY")]
        [TestCase("TO", "TO")]
        public void Escape_WhenValueIsAnOperatorWord_EscapesItSoSolrReadsAValue(string value, string expected)
        {
            Assert.That(QueryValue.Escape(value), Is.EqualTo(expected));
        }

        [Test]
        public void Quote_WhenValueHasQuotesAndBackslashes_EscapesThem()
        {
            var result = QueryValue.Quote(@"say ""hi"" \ bye");

            Assert.That(result, Is.EqualTo(@"""say \""hi\"" \\ bye"""));
        }

        [Test]
        public void Format_WhenCultureUsesCommaDecimals_UsesInvariantNumbers()
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            Assert.Multiple(() =>
            {
                Assert.That(QueryValue.Format(5.5), Is.EqualTo("5.5"));
                Assert.That(QueryValue.Format(1234.5m), Is.EqualTo("1234.5"));
            });
        }

        [Test]
        public void Format_WhenValueIsBoolOrDate_UsesSolrFormat()
        {
            Assert.Multiple(() =>
            {
                Assert.That(QueryValue.Format(true), Is.EqualTo("true"));
                Assert.That(QueryValue.Format(new DateTime(2023, 4, 22, 13, 5, 9, DateTimeKind.Utc)), Is.EqualTo("2023-04-22T13:05:09Z"));
            });
        }

        [Test]
        public void Format_WhenValueIsADateOnly_WritesMidnightUtc()
        {
            Assert.That(QueryValue.Format(new DateOnly(2026, 6, 15)), Is.EqualTo("2026-06-15T00:00:00Z"));
        }

        [TestCase(12, 30, 0, 0)]
        [TestCase(12, 30, 45, 0)]
        [TestCase(0, 0, 0, 0)]
        [TestCase(23, 59, 59, 123)]
        public void Format_WhenValueIsATimeOnly_MatchesHowItIsSaved(int hour, int minute, int second, int millisecond)
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            var time = new TimeOnly(hour, minute, second, millisecond);

            var saved = System.Text.Json.JsonSerializer.Serialize(time).Trim('"');

            Assert.That(QueryValue.Format(time), Is.EqualTo(saved));
        }

        [TestCase(null, "*")]
        [TestCase("*", "*")]
        [TestCase("NOW-2DAYS", "\"NOW-2DAYS\"")]
        [TestCase(15, "\"15\"")]
        public void RangeBound_WhenCalled_QuotesEverythingButOpenBounds(object? value, string expected)
        {
            Assert.That(QueryValue.RangeBound(value), Is.EqualTo(expected));
        }

        [Test]
        public void Render_WhenByFieldHasUserInput_EscapesTheValue()
        {
            var result = new ByField("name_s", "x OR *:*").Render(new Builder());

            Assert.That(result, Is.EqualTo(@"name_s:x\ OR\ \*\:\*"));
        }

        [Test]
        public void BuildParameters_WhenCalled_ReturnsUnencodedSolrParameters()
        {
            var query = new QueryBuilder(
                new Q(new ByField("name_s", "a&b")),
                new FQ(new ByField("type_i", 3)),
                new Rows(5));

            var result = query.BuildParameters(new Builder());

            Assert.That(result, Is.EqualTo(new[]
            {
                new KeyValuePair<string, string>("fq", "type_i:3"),
                new KeyValuePair<string, string>("q", @"name_s:a\&b"),
                new KeyValuePair<string, string>("rows", "5"),
                new KeyValuePair<string, string>("indent", "false")
            }));
        }

        [Test]
        public void Render_WhenValueIsEmpty_SearchesForAnEmptyValue()
        {
            var query = new ByField("name_s", string.Empty);

            Assert.That(query.Render(new Builder()), Is.EqualTo("name_s:\"\""));
        }

        [Test]
        public void ByField_WhenValueIsNull_ThrowsBeforeAnythingIsSent()
        {
            var exception = Assert.Throws<ArgumentNullException>(() => new ByField("name_s", null!));

            Assert.That(exception?.Message, Does.Contain("-field_name:*"));
        }

        [Test]
        public void StartAndRows_WhenNegative_ThrowBeforeAnythingIsSent()
        {
            Assert.Multiple(() =>
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => new Start(-1));
                Assert.Throws<ArgumentOutOfRangeException>(() => new Rows(-1));
            });
        }
    }
}
