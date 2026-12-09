namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Linq.Expressions;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    // Asks Solr for one property's nested documents. Solr's [child] transformer returns them in the order they were saved, and can't sort or skip,
    // so a sort or a Skip uses the [subquery] transformer instead, which runs a search for each result.
    internal sealed class ChildDocuments
    {
        // A subquery on SolrCloud reserves memory for every row it could return, and a very large number crashes Solr, so "all of them" has a ceiling.
        private const int MostSubqueryChildren = 10_000;

        private const string ParameterPrefix = "solrcore.children";
        private const string SavedOrder = "_docid_ asc";

        private readonly Query? _filter;
        private readonly int? _limit;
        private readonly int? _skip;
        private readonly SortField[] _sortFields;

        private ChildDocuments(string fieldName, Query? filter, int? limit, int? skip, SortField[] sortFields)
        {
            FieldName = fieldName;
            _filter = filter;
            _limit = limit;
            _skip = skip;
            _sortFields = sortFields;
        }

        public string FieldName { get; }

        private bool UsesSubquery => _sortFields.Length > 0 || _skip.HasValue;

        // Reads Where, OrderBy, ThenBy, Skip and Take written on the property, like item => item.Parts.Where(...).OrderBy(...).Take(5), the way EF Core's Include does.
        public static ChildDocuments Create(LambdaExpression children, LambdaExpression? filter, int? limit)
        {
            var steps = new List<MethodCallExpression>();
            var property = FieldPath.RemoveConversions(children.Body);
            while (property is MethodCallExpression call && call.Method.DeclaringType == typeof(Enumerable))
            {
                steps.Insert(0, call);
                property = FieldPath.RemoveConversions(call.Arguments[0]);
            }

            var fieldName = FieldPath.GetFieldName(Expression.Lambda(property, children.Parameters));
            var filters = new List<Query>();
            if (filter != null)
            {
                filters.Add(PredicateTranslator.Translate(filter));
            }

            var sortFields = new List<SortField>();
            int? skip = null;
            int? take = null;
            foreach (var step in steps)
            {
                if (take.HasValue || (skip.HasValue && step.Method.Name != nameof(Enumerable.Take)))
                {
                    throw new NotSupportedException($"{step.Method.Name} after Skip or Take in {children} can't be sent to Solr. Put Where and the sort first, then Skip, then Take.");
                }

                switch (step.Method.Name)
                {
                    case nameof(Enumerable.Where):
                        filters.Add(PredicateTranslator.Translate(GetLambda(step, children)));
                        break;
                    case nameof(Enumerable.OrderBy):
                        sortFields = [SortField.Create(GetLambda(step, children), SortDirection.Asc)];
                        break;
                    case nameof(Enumerable.OrderByDescending):
                        sortFields = [SortField.Create(GetLambda(step, children), SortDirection.Desc)];
                        break;
                    case nameof(Enumerable.ThenBy):
                        sortFields.Add(SortField.Create(GetLambda(step, children), SortDirection.Asc));
                        break;
                    case nameof(Enumerable.ThenByDescending):
                        sortFields.Add(SortField.Create(GetLambda(step, children), SortDirection.Desc));
                        break;
                    case nameof(Enumerable.Skip):
                        skip = GetCount(step, children, minimum: 0);
                        break;
                    case nameof(Enumerable.Take):
                        take = GetCount(step, children, minimum: 1);
                        break;
                    default:
                        throw new NotSupportedException($"{step.Method.Name} in {children} can't be sent to Solr. Use Where, OrderBy, OrderByDescending, ThenBy, ThenByDescending, Skip and Take.");
                }
            }

            var childFilters = filters.Where(childFilter => childFilter is not AllQuery).ToArray();
            var combinedFilter = childFilters.Length switch
            {
                0 => null,
                1 => childFilters[0],
                _ => new AndOperator(childFilters)
            };
            var mostChildren = take.HasValue && limit.HasValue ? Math.Min(take.Value, limit.Value) : take ?? limit;
            return new ChildDocuments(fieldName, combinedFilter, mostChildren, skip, sortFields.ToArray());
        }

        public Query CreateTransformer(int index)
        {
            return UsesSubquery ? new Parameter(_ => $"{FieldName}:[subquery]") : new Parameter(_ => RenderChildTransformer(index));
        }

        public IEnumerable<Query> CreateParameters(int index)
        {
            if (!UsesSubquery)
            {
                yield return new Parameter(builder => $"{GetParameterName(index)}={RenderFilter(builder)}");
                yield break;
            }

            // The children of a document share its id in _root_. The term parser reads the id whole, where the terms parser would split it at commas.
            yield return new Parameter(_ => $"{FieldName}.q={{!term f=_root_ v=$row.id}}");
            yield return new Parameter(builder => $"{FieldName}.fq={RenderFilter(builder)}");
            yield return new Parameter(_ => $"{FieldName}.fl=*");
            yield return new Parameter(_ => $"{FieldName}.rows={(_limit ?? MostSubqueryChildren).ToString(CultureInfo.InvariantCulture)}");
            if (_skip.HasValue)
            {
                yield return new Parameter(_ => $"{FieldName}.start={_skip.Value.ToString(CultureInfo.InvariantCulture)}");
            }

            // Ties keep the order the children were saved in, the way LINQ's OrderBy does.
            yield return new SortFields(_sortFields, $"{FieldName}.sort", SavedOrder);
        }

        private static LambdaExpression GetLambda(MethodCallExpression step, LambdaExpression children)
        {
            if (step.Arguments.Count == 2 && FieldPath.RemoveConversions(step.Arguments[1]) is LambdaExpression { Parameters.Count: 1 } lambda)
            {
                return lambda;
            }

            throw new NotSupportedException($"This form of {step.Method.Name} in {children} can't be sent to Solr. Pass it one lambda, like part => part.Price.");
        }

        private static int GetCount(MethodCallExpression step, LambdaExpression children, int minimum)
        {
            if (step.Arguments.Count == 2 && ExpressionValues.Evaluate(step.Arguments[1]) is int count && count >= minimum)
            {
                return count;
            }

            throw new ArgumentOutOfRangeException(nameof(children), $"{step.Method.Name} in {children} needs a number of at least {minimum}.");
        }

        private static string GetParameterName(int index)
        {
            return ParameterPrefix + index.ToString(CultureInfo.InvariantCulture);
        }

        // The filter goes in its own parameter, referenced as $name, because the transformer can't read a quote or a backslash inside its own options.
        // Solr 8 returns only 10 children unless a limit is given, and -1 means every child on every version.
        private string RenderChildTransformer(int index)
        {
            var limit = (_limit ?? -1).ToString(CultureInfo.InvariantCulture);
            return $"[child childFilter=${GetParameterName(index)} limit={limit}]";
        }

        // _nest_path_ keeps other nested properties out. Quoting the path avoids escaping its slash, which Solr reads as the start of a regex.
        private string RenderFilter(Builder builder)
        {
            var path = $"_nest_path_:\"/{FieldName}\"";
            return _filter == null ? path : $"+{path} +({_filter.Render(new Builder(builder.Translations))})";
        }

        private sealed class Parameter : Query
        {
            private readonly Func<Builder, string> _render;

            public Parameter(Func<Builder, string> render)
            {
                _render = render;
            }

            public override string Render(Builder builder)
            {
                return _render(builder);
            }
        }
    }
}
