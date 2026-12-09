namespace SolrCore.Linq
{
    using System;
    using SolrCore.QueryBuilder;

    internal sealed class ChildMatchQuery : Query
    {
        internal const string TopLevelDocuments = "*:* -_nest_path_:*";

        private readonly string _childFieldName;
        private readonly Query? _childFilter;

        public ChildMatchQuery(string childFieldName, Query? childFilter)
        {
            _childFieldName = childFieldName;
            _childFilter = childFilter;
        }

        // The child query goes in v='...' instead of after the braces, so the parent query still works next to other clauses like active_b:true AND ...
        // score=max passes the best child's score up to the parent. Without it the parent scores 0, so Any in a Search and Solr.Boost around it would change nothing.
        public override string Render(Builder builder)
        {
            var childBuilder = new Builder(builder.Translations);
            var childFilters = _childFilter == null ? Array.Empty<Query>() : new[] { _childFilter };
            new PlusNestPath(new NestPath(_childFieldName), childFilters).Build(childBuilder);
            return $"{{!parent which=\"{TopLevelDocuments}\" score=max v='{EscapeForSingleQuotes(childBuilder.Sb.ToString())}'}}";
        }

        internal static string EscapeForSingleQuotes(string value)
        {
            return value.Replace(@"\", @"\\").Replace("'", @"\'");
        }
    }
}
