namespace SolrCoreIntegrationTests
{
    using System.Linq.Expressions;
    using System.Reflection;
    using Models;
    using SolrCore;
    using SolrCore.Linq;

    // Builds random conditions from a fixed seed, runs each in Solr and as plain C# over the same products, and expects the same matches.
    // Set SOLRCORE_RANDOM_CONDITIONS to run more than the default number of conditions.
    public class LinqRandomConditionTests
    {
        private const int DefaultConditionCount = 150;
        private const int ProductCount = 40;

        private static readonly string?[] Names = { "Bike", "bike", "Bell", "Bike Lock", "O'Brien", @"C:\bolt", "\"q\"", "Café", "a:b (c)", "*", "Ba", null };
        private static readonly string[] NamePrefixes = { "B", "Bi", "Bike ", "O'", @"C:\", "\"", "Ca", "a:", "*", "x" };
        private static readonly double?[] Prices = { null, 0, 5, 7.5, 10, 20, -1, 1000, 0.1 };
        private static readonly int?[] Quantities = { null, 0, 1, 2, -3, int.MaxValue };
        private static readonly string[] TagValues = { "red", "blue", "red blue", "sport", "a:b" };
        private static readonly DateTime[] Dates =
        {
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 1, 1, 0, 0, 0, 1, DateTimeKind.Utc),
            new DateTime(2026, 6, 15, 12, 30, 0, DateTimeKind.Utc),
            new DateTime(1999, 12, 31, 23, 59, 59, DateTimeKind.Utc)
        };

        private static readonly MethodInfo StartsWith = typeof(string).GetMethod(nameof(string.StartsWith), new[] { typeof(string) })!;
        private static readonly MethodInfo ListContains = typeof(List<string>).GetMethod(nameof(List<string>.Contains))!;
        private static readonly MethodInfo EnumerableContains = typeof(Enumerable).GetMethods().Single(method => method.Name == nameof(Enumerable.Contains) && method.GetParameters().Length == 2).MakeGenericMethod(typeof(string));
        private static readonly MethodInfo AnyPart = typeof(Enumerable).GetMethods().Single(method => method.Name == nameof(Enumerable.Any) && method.GetParameters().Length == 2).MakeGenericMethod(typeof(Part));
        private static readonly MethodInfo AllParts = typeof(Enumerable).GetMethods().Single(method => method.Name == nameof(Enumerable.All)).MakeGenericMethod(typeof(Part));
        private static readonly MethodInfo Boost = typeof(Solr).GetMethod(nameof(Solr.Boost))!;
        private static readonly ExpressionType[] Comparisons = { ExpressionType.Equal, ExpressionType.NotEqual, ExpressionType.LessThan, ExpressionType.LessThanOrEqual, ExpressionType.GreaterThan, ExpressionType.GreaterThanOrEqual };

        private readonly string _tag = Guid.NewGuid().ToString("N");
        private List<Product> _products = new();

        [OneTimeSetUp]
        public async Task AddProductsAsync()
        {
            var random = new Random(20261208);
            _products = Enumerable.Range(0, ProductCount).Select(_ => CreateProduct(random)).ToList();
            _products.ForEach(product => product.Tag = _tag);
            await SolrServer.Products.AddRangeAsync(_products, SolrCommit.Hard);
        }

        [TestCaseSource(nameof(Conditions))]
        public async Task WhereAndSearch_WithARandomCondition_ReturnWhatTheSameCSharpReturns(Expression<Func<Product, bool>> predicate)
        {
            var compiled = predicate.Compile();
            var expected = _products.Where(compiled).Select(product => product.Id).ToList();

            var filtered = await Tagged().Where(predicate).Take(ProductCount).ToListAsync();
            var searched = await Tagged().Search(predicate).Take(ProductCount).ToListAsync();
            var count = await Tagged().Where(predicate).CountAsync();

            Assert.Multiple(() =>
            {
                Assert.That(filtered.Select(product => product.Id), Is.EquivalentTo(expected), "Where");
                Assert.That(searched.Select(product => product.Id), Is.EquivalentTo(expected), "Search");
                Assert.That(count, Is.EqualTo(expected.Count), "CountAsync");
            });
        }

        private static IEnumerable<TestCaseData> Conditions()
        {
            var count = int.TryParse(Environment.GetEnvironmentVariable("SOLRCORE_RANDOM_CONDITIONS"), out var configured) ? configured : DefaultConditionCount;
            var random = new Random(7);
            var product = Expression.Parameter(typeof(Product), "product");
            for (var index = 0; index < count; index++)
            {
                var body = CreateCondition(random, product, depth: random.Next(0, 4));
                var predicate = Expression.Lambda<Func<Product, bool>>(body, product);
                yield return new TestCaseData(predicate).SetArgDisplayNames($"{index}: {predicate.Body}");
            }
        }

        internal static Expression CreateCondition(Random random, ParameterExpression product, int depth)
        {
            if (depth == 0)
            {
                return CreateProductCondition(random, product);
            }

            return random.Next(5) switch
            {
                0 => Expression.AndAlso(CreateCondition(random, product, depth - 1), CreateCondition(random, product, depth - 1)),
                1 => Expression.OrElse(CreateCondition(random, product, depth - 1), CreateCondition(random, product, depth - 1)),
                2 => Expression.Not(CreateCondition(random, product, depth - 1)),
                3 => Expression.Call(Boost, CreateCondition(random, product, depth - 1), Expression.Constant(Pick(random, new[] { 0.5, 2.0, 10.0 }))),
                _ => CreateProductCondition(random, product)
            };
        }

        private static Expression CreateProductCondition(Random random, ParameterExpression product)
        {
            var name = Expression.Property(product, nameof(Product.Name));
            var price = Expression.Property(product, nameof(Product.Price));
            var quantity = Expression.Property(product, nameof(Product.Quantity));
            var tags = Expression.Property(product, nameof(Product.Tags));
            var parts = Expression.Property(product, nameof(Product.Parts));
            switch (random.Next(14))
            {
                case 0:
                    return Compare(random, name, Pick(random, Names.Append("Nope").ToArray()), equalityOnly: true);
                case 1:
                    return Compare(random, price, Pick(random, Prices.Append(3.3).ToArray()));
                case 2:
                    return Compare(random, quantity, Pick(random, Quantities.Append(99).ToArray()));
                case 3:
                    return Compare(random, Expression.Property(product, nameof(Product.CreatedDate)), Pick(random, Dates));
                case 4:
                    return Expression.Property(random.Next(2) == 0 ? price : quantity, nameof(Nullable<int>.HasValue));
                case 5:
                    return Expression.AndAlso(Expression.NotEqual(tags, Expression.Constant(null, typeof(List<string>))), Expression.Call(tags, ListContains, Expression.Constant(Pick(random, TagValues))));
                case 6:
                    return Expression.AndAlso(Expression.NotEqual(name, Expression.Constant(null, typeof(string))), Expression.Call(name, StartsWith, Expression.Constant(Pick(random, NamePrefixes))));
                case 7:
                    var names = Names.Where(_ => random.Next(3) == 0).ToArray();
                    return Expression.Call(EnumerableContains, Expression.Constant(names), name);
                case 8:
                    return Expression.AndAlso(Expression.NotEqual(parts, Expression.Constant(null, typeof(List<Part>))), Expression.Call(AnyPart, parts, CreatePartCondition(random)));
                case 9:
                    return Expression.OrElse(Expression.Equal(parts, Expression.Constant(null, typeof(List<Part>))), Expression.Call(AllParts, parts, CreatePartCondition(random)));
                case 10:
                    return random.Next(2) == 0 ? Expression.Equal(parts, Expression.Constant(null, typeof(List<Part>))) : Expression.NotEqual(parts, Expression.Constant(null, typeof(List<Part>)));
                case 11:
                    return random.Next(2) == 0 ? Expression.Equal(name, Expression.Constant(null, typeof(string))) : Expression.NotEqual(price, Expression.Constant(null, typeof(double?)));
                case 12:
                    return Expression.Property(product, nameof(Product.Active));
                default:
                    var anyPart = Expression.Call(AnyPart, parts, CreatePartCondition(random));
                    return Expression.AndAlso(Expression.NotEqual(parts, Expression.Constant(null, typeof(List<Part>))), Expression.Call(Boost, anyPart, Expression.Constant(3.0)));
            }
        }

        private static LambdaExpression CreatePartCondition(Random random)
        {
            var part = Expression.Parameter(typeof(Part), "part");
            var price = Expression.Property(part, nameof(Part.Price));
            var name = Expression.Property(part, nameof(Part.Name));
            Expression body = random.Next(4) switch
            {
                0 => Compare(random, price, Pick(random, Prices)),
                1 => Compare(random, name, Pick(random, Names), equalityOnly: true),
                2 => Expression.AndAlso(Compare(random, price, Pick(random, Prices.Where(value => value != null).ToArray())), Compare(random, name, Pick(random, Names), equalityOnly: true)),
                _ => Expression.Not(Compare(random, price, Pick(random, Prices.Where(value => value != null).ToArray())))
            };
            return Expression.Lambda<Func<Part, bool>>(body, part);
        }

        private static Expression Compare(Random random, MemberExpression member, object? value, bool equalityOnly = false)
        {
            var comparison = equalityOnly ? Pick(random, new[] { ExpressionType.Equal, ExpressionType.NotEqual }) : Pick(random, Comparisons);
            if (value == null)
            {
                comparison = random.Next(2) == 0 ? ExpressionType.Equal : ExpressionType.NotEqual;
            }

            var constant = Expression.Constant(value, member.Type);
            // Putting the value first checks that SolrCore mirrors the comparison.
            return random.Next(4) == 0
                ? Expression.MakeBinary(Mirror(comparison), constant, member)
                : Expression.MakeBinary(comparison, member, constant);
        }

        private static ExpressionType Mirror(ExpressionType comparison)
        {
            return comparison switch
            {
                ExpressionType.LessThan => ExpressionType.GreaterThan,
                ExpressionType.LessThanOrEqual => ExpressionType.GreaterThanOrEqual,
                ExpressionType.GreaterThan => ExpressionType.LessThan,
                ExpressionType.GreaterThanOrEqual => ExpressionType.LessThanOrEqual,
                _ => comparison
            };
        }

        internal static Product CreateProduct(Random random)
        {
            var tags = TagValues.Where(_ => random.Next(3) == 0).ToList();
            var parts = Enumerable.Range(0, random.Next(4)).Select(_ => new Part { Name = Pick(random, Names), Price = Pick(random, Prices) }).ToList();
            return new Product
            {
                Name = Pick(random, Names),
                Price = Pick(random, Prices),
                Quantity = Pick(random, Quantities),
                CreatedDate = Pick(random, Dates),
                Tags = tags.Count == 0 ? null : tags,
                Parts = parts.Count == 0 ? null : parts
            };
        }

        private static T Pick<T>(Random random, T[] values)
        {
            return values[random.Next(values.Length)];
        }

        private SolrQuery<string, Product> Tagged()
        {
            return SolrServer.Products.Where(product => product.Tag == _tag);
        }
    }
}
