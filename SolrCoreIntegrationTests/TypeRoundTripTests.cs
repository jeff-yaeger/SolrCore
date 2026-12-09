namespace SolrCoreIntegrationTests
{
    using System.Linq.Expressions;
    using System.Text.Json.Serialization;
    using Microsoft.Extensions.DependencyInjection;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    // Saves one property at a time and reads it back, to find values that change on the way through Solr without an error.
    [TestFixture(false)]
#if NET9_0_OR_GREATER
    [TestFixture(true)]
#endif
    public class TypeRoundTripTests
    {
        private readonly bool _useJsonContext;
        private ServiceProvider _provider = null!;
        private ISolrRepository<string, TypeSample> _samples = null!;

        public TypeRoundTripTests(bool useJsonContext)
        {
            _useJsonContext = useJsonContext;
        }

        public enum Size
        {
            Small = 1,
            Large = 2
        }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public enum Shade
        {
            Dark = 1,
            LightGray = 2
        }

        [OneTimeSetUp]
        public void CreateRepository()
        {
            var services = new ServiceCollection();
            var solr = services.AddSolrCore(options => options.BaseAddress = SolrServer.Address).AddSolrRepository<string, TypeSample>(SolrServer.CoreName);
            SolrServer.ApplyJsonContext(solr, _useJsonContext);
            _provider = services.BuildServiceProvider();
            _samples = _provider.GetRequiredService<ISolrRepository<string, TypeSample>>();
        }

        [OneTimeTearDown]
        public void DisposeRepository()
        {
            _provider.Dispose();
        }

        [TestCaseSource(nameof(ExactCases))]
        public async Task AddAndRead_WithAValue_ReturnsTheSameValue(string property, object? value)
        {
            var readBack = await AddAndReadAsync(property, value);

            Assert.That(readBack, Is.EqualTo(value));
        }

        [TestCaseSource(nameof(ChangedCases))]
        public async Task AddAndRead_WhenSolrChangesTheValue_ReturnsWhatTheReadmeDescribes(string property, object? value, object? expected)
        {
            var readBack = await AddAndReadAsync(property, value);

            Assert.That(readBack, Is.EqualTo(expected));
        }

        [TestCaseSource(nameof(ExactCases))]
        public async Task Lookups_WithAValue_FindTheDocument(string property, object? value)
        {
            var propertyInfo = typeof(TypeSample).GetProperty(property)!;
            var sample = new TypeSample();
            propertyInfo.SetValue(sample, value);
            await _samples.AddAsync(sample, SolrCommit.Soft);

            var isList = value is System.Collections.IEnumerable and not string;
            var lookups = isList ? ((System.Collections.IEnumerable)value!).Cast<object>().Distinct().ToArray() : new[] { value! };
            var results = new List<(object Lookup, long ByLinq, long ByField)>();
            foreach (var lookup in lookups)
            {
                var condition = isList ? CreateContains(propertyInfo, lookup) : CreateEquals(propertyInfo, lookup);
                var byLinq = await _samples.Where(sampleItem => sampleItem.Id == sample.Id).Where(condition).CountAsync();
                var byField = await _samples.GetAsync(new QueryBuilder(new Q(new ByField(property, lookup)), new FQ(new ByField("id", sample.Id))));
                results.Add((lookup, byLinq, byField.Response.NumFound));
            }

            Assert.Multiple(() =>
            {
                foreach (var result in results)
                {
                    Assert.That(result.ByLinq, Is.EqualTo(1), $"LINQ {(isList ? "Contains" : "==")} {Describe(result.Lookup)}");
                    Assert.That(result.ByField, Is.EqualTo(1), $"ByField {Describe(result.Lookup)}");
                }
            });
        }

        [Test]
        public async Task Lookups_WithAnEnum_FindTheDocumentWithLinq()
        {
            var sample = new TypeSample { Enum = Size.Large };
            await _samples.AddAsync(sample, SolrCommit.Soft);

            var count = await _samples.Where(item => item.Id == sample.Id && item.Enum == Size.Large).CountAsync();

            Assert.That(count, Is.EqualTo(1));
        }

        // A JsonConverter on the property or the enum type saves the name, so LINQ has to search for the name too.
        [Test]
        public async Task Lookups_WithEnumsSavedByName_FindTheDocumentWithLinq()
        {
            var sample = new TypeSample { EnumName = Size.Large, Shades = new List<Shade> { Shade.Dark, Shade.LightGray } };
            await _samples.AddAsync(sample, SolrCommit.Soft);
            var sizes = new Size?[] { Size.Small, Size.Large };
            var sameSample = _samples.Where(item => item.Id == sample.Id);

            var equal = await sameSample.Where(item => item.EnumName == Size.Large).CountAsync();
            var notEqual = await sameSample.Where(item => item.EnumName != Size.Small).CountAsync();
            var oneOf = await sameSample.Where(item => sizes.Contains(item.EnumName)).CountAsync();
            var inList = await sameSample.Where(item => item.Shades!.Contains(Shade.LightGray)).CountAsync();
            var wrongName = await sameSample.Where(item => item.EnumName == Size.Small).CountAsync();
            var byFieldName = await _samples.GetAsync(new QueryBuilder(new Q(new ByField(nameof(TypeSample.EnumName), Size.Large)), new FQ(new ByField("id", sample.Id))));
            var byFieldNumber = await _samples.GetAsync(new QueryBuilder(new Q(new ByField(nameof(TypeSample.Enum), (int)Size.Large)), new FQ(new ByField("id", sample.Id))));
            var readBack = await sameSample.FirstOrDefaultAsync();

            Assert.Multiple(() =>
            {
                Assert.That(equal, Is.EqualTo(1), "==");
                Assert.That(notEqual, Is.EqualTo(1), "!=");
                Assert.That(oneOf, Is.EqualTo(1), "Contains on a list of values");
                Assert.That(inList, Is.EqualTo(1), "Contains on the property");
                Assert.That(wrongName, Is.EqualTo(0), "another name");
                Assert.That(byFieldName.Response.NumFound, Is.EqualTo(1), "ByField with the enum");
                Assert.That(byFieldNumber.Response.NumFound, Is.EqualTo(0), "ByField with a number on a field that has no value");
                Assert.That(readBack?.EnumName, Is.EqualTo(Size.Large));
                Assert.That(readBack?.Shades, Is.EqualTo(new[] { Shade.Dark, Shade.LightGray }));
            });
        }

        private static IEnumerable<TestCaseData> ExactCases()
        {
            var cases = new (string Property, object? Value)[]
            {
                (nameof(TypeSample.Int), int.MinValue), (nameof(TypeSample.Int), int.MaxValue),
                (nameof(TypeSample.Long), long.MinValue), (nameof(TypeSample.Long), long.MaxValue), (nameof(TypeSample.Long), 9007199254740993L),
                (nameof(TypeSample.Float), float.MaxValue), (nameof(TypeSample.Float), float.Epsilon), (nameof(TypeSample.Float), 0.1f),
                (nameof(TypeSample.Double), double.MaxValue), (nameof(TypeSample.Double), double.Epsilon), (nameof(TypeSample.Double), 0.1 + 0.2),
                (nameof(TypeSample.Double), double.NaN), (nameof(TypeSample.Double), double.PositiveInfinity), (nameof(TypeSample.Double), double.NegativeInfinity),
                (nameof(TypeSample.Decimal), 0.1m), (nameof(TypeSample.Decimal), -1234.5678m),
                (nameof(TypeSample.Bool), true), (nameof(TypeSample.Bool), false),
                (nameof(TypeSample.Date), new DateTime(2026, 6, 15, 12, 30, 45, 123, DateTimeKind.Utc)),
                (nameof(TypeSample.Date), DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc)),
                (nameof(TypeSample.Date), new DateTime(9999, 12, 31, 23, 59, 59, 999, DateTimeKind.Utc)),
                (nameof(TypeSample.DateOffset), new DateTimeOffset(2026, 6, 15, 12, 30, 45, TimeSpan.FromHours(-7))),
                (nameof(TypeSample.DateOffset), new DateTimeOffset(2026, 6, 15, 12, 30, 45, TimeSpan.Zero)),
                (nameof(TypeSample.Guid), Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e")),
                (nameof(TypeSample.Char), 'x'), (nameof(TypeSample.Char), '\''),
                (nameof(TypeSample.Byte), byte.MaxValue), (nameof(TypeSample.Short), short.MinValue), (nameof(TypeSample.UInt), uint.MaxValue),
                (nameof(TypeSample.DateOnly), new DateOnly(2026, 6, 15)), (nameof(TypeSample.DateOnly), DateOnly.MinValue),
                (nameof(TypeSample.TimeOnly), new TimeOnly(12, 30, 45)), (nameof(TypeSample.TimeOnly), new TimeOnly(23, 59, 59, 123)),
                (nameof(TypeSample.TimeSpan), TimeSpan.FromMinutes(90)),
                (nameof(TypeSample.Ints), new List<int> { 3, 1, 2, 2 }),
                (nameof(TypeSample.Doubles), new[] { 1.5, -2.25, double.NaN }),
                (nameof(TypeSample.Dates), new List<DateTime> { new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) }),
                (nameof(TypeSample.DateOnlys), new List<DateOnly> { new DateOnly(2026, 1, 1), new DateOnly(2025, 12, 31) }),
                (nameof(TypeSample.Strings), new[] { "b", "a", "a" }),
                (nameof(TypeSample.Text), " padded "), (nameof(TypeSample.Text), "line\nbreak\ttab"), (nameof(TypeSample.Text), "\u0000\u0001"),
                (nameof(TypeSample.Text), "🚲 日本語"), (nameof(TypeSample.Text), new string('x', 30000))
            };
            return cases.Select((sample, index) => new TestCaseData(sample.Property, sample.Value).SetArgDisplayNames($"{index}: {sample.Property} {Describe(sample.Value)}"));
        }

        private static IEnumerable<TestCaseData> ChangedCases()
        {
            var local = new DateTime(2026, 6, 15, 12, 30, 45, DateTimeKind.Local);
            var cases = new (string Property, object? Value, object? Expected, string Reason)[]
            {
                (nameof(TypeSample.Date), local, local.ToUniversalTime(), "local dates come back in UTC"),
                (nameof(TypeSample.Date), new DateTime(2026, 6, 15, 12, 30, 45, DateTimeKind.Unspecified), new DateTime(2026, 6, 15, 12, 30, 45, DateTimeKind.Utc), "unspecified dates are taken as UTC"),
                (nameof(TypeSample.Date), new DateTime(2026, 6, 15, 12, 30, 45, 123, DateTimeKind.Utc).AddTicks(4567), new DateTime(2026, 6, 15, 12, 30, 45, 123, DateTimeKind.Utc), "Solr keeps milliseconds"),
                (nameof(TypeSample.Decimal), 12345678901234567890.123m, 12345678901234567000m, "a double field keeps about 16 digits"),
                (nameof(TypeSample.Text), string.Empty, null, "Solr drops blank values"),
                (nameof(TypeSample.Strings), new[] { "b", string.Empty, "a" }, new[] { "b", "a" }, "Solr drops blank values"),
                (nameof(TypeSample.Double), -0.0, 0.0, "Solr reads -0 as 0"),
                (nameof(TypeSample.Text), "\uD83D", "�", "half of a surrogate pair isn't valid UTF-8")
            };
            return cases.Select(sample => new TestCaseData(sample.Property, sample.Value, sample.Expected).SetArgDisplayNames($"{sample.Property}: {sample.Reason}"));
        }

        private static Expression<Func<TypeSample, bool>> CreateEquals(System.Reflection.PropertyInfo propertyInfo, object value)
        {
            var item = Expression.Parameter(typeof(TypeSample), "item");
            return Expression.Lambda<Func<TypeSample, bool>>(Expression.Equal(Expression.Property(item, propertyInfo), Expression.Constant(value, propertyInfo.PropertyType)), item);
        }

        // Written the way the C# compiler writes item.Ints.Contains(2): List's own Contains, or Enumerable.Contains for an array.
        private static Expression<Func<TypeSample, bool>> CreateContains(System.Reflection.PropertyInfo propertyInfo, object value)
        {
            var item = Expression.Parameter(typeof(TypeSample), "item");
            var list = Expression.Property(item, propertyInfo);
            var elementType = propertyInfo.PropertyType.IsArray ? propertyInfo.PropertyType.GetElementType()! : propertyInfo.PropertyType.GetGenericArguments()[0];
            var element = Expression.Constant(value, elementType);
            var listContains = propertyInfo.PropertyType.GetMethod(nameof(List<object>.Contains), new[] { elementType });
            var contains = listContains != null
                ? Expression.Call(list, listContains, element)
                : Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new[] { elementType }, list, element);
            return Expression.Lambda<Func<TypeSample, bool>>(contains, item);
        }

        private async Task<object?> AddAndReadAsync(string property, object? value)
        {
            var propertyInfo = typeof(TypeSample).GetProperty(property)!;
            var sample = new TypeSample();
            propertyInfo.SetValue(sample, value);

            await _samples.AddAsync(sample, SolrCommit.Soft);
            var readBack = await _samples.Where(item => item.Id == sample.Id).FirstOrDefaultAsync();

            return propertyInfo.GetValue(readBack);
        }

        private static string Describe(object? value)
        {
            var text = value switch
            {
                null => "null",
                DateTime date => $"{date:O} {date.Kind}",
                System.Collections.IEnumerable list and not string => string.Join(",", list.Cast<object>()),
                _ => value.ToString() ?? string.Empty
            };
            return text.Length > 30 ? text[..30] + "..." : text;
        }

        public class TypeSample : SolrEntity<TypeSample>, ISolrDocument<string>
        {
            [SolrFieldName("id")]
            public string Id { get; set; } = System.Guid.NewGuid().ToString();

            [SolrFieldName("sample_int_i")]
            public int? Int { get; set; }

            [SolrFieldName("sample_long_l")]
            public long? Long { get; set; }

            [SolrFieldName("sample_float_f")]
            public float? Float { get; set; }

            [SolrFieldName("sample_double_d")]
            public double? Double { get; set; }

            [SolrFieldName("sample_decimal_d")]
            public decimal? Decimal { get; set; }

            [SolrFieldName("sample_bool_b")]
            public bool? Bool { get; set; }

            [SolrFieldName("sample_date_dt")]
            public DateTime? Date { get; set; }

            [SolrFieldName("sample_offset_dt")]
            public DateTimeOffset? DateOffset { get; set; }

            [SolrFieldName("sample_guid_s")]
            public Guid? Guid { get; set; }

            [SolrFieldName("sample_enum_i")]
            public Size? Enum { get; set; }

            [SolrFieldName("sample_enumname_s")]
            [JsonConverter(typeof(JsonStringEnumConverter))]
            public Size? EnumName { get; set; }

            [SolrFieldName("sample_shades_ss")]
            public List<Shade>? Shades { get; set; }

            [SolrFieldName("sample_char_s")]
            public char? Char { get; set; }

            [SolrFieldName("sample_byte_i")]
            public byte? Byte { get; set; }

            [SolrFieldName("sample_short_i")]
            public short? Short { get; set; }

            [SolrFieldName("sample_uint_l")]
            public uint? UInt { get; set; }

            [SolrFieldName("sample_dateonly_dt")]
            public DateOnly? DateOnly { get; set; }

            [SolrFieldName("sample_timeonly_s")]
            public TimeOnly? TimeOnly { get; set; }

            [SolrFieldName("sample_timespan_s")]
            public TimeSpan? TimeSpan { get; set; }

            [SolrFieldName("sample_ints_is")]
            public List<int>? Ints { get; set; }

            [SolrFieldName("sample_doubles_ds")]
            public double[]? Doubles { get; set; }

            [SolrFieldName("sample_dates_dts")]
            public List<DateTime>? Dates { get; set; }

            [SolrFieldName("sample_dateonlys_dts")]
            public List<DateOnly>? DateOnlys { get; set; }

            [SolrFieldName("sample_strings_ss")]
            public string[]? Strings { get; set; }

            [SolrFieldName("sample_text_s")]
            public string? Text { get; set; }
        }
    }
}
