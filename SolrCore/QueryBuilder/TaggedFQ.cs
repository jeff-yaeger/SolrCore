namespace SolrCore.QueryBuilder
{
    using System;
    using SolrCore.Query;

    public class TaggedFQ : FQ
    {
        private const string LocalParametersStart = "{!";

        private readonly string _tag;

        public TaggedFQ(string tag, params IQuery[] queries)
            : base(queries)
        {
            ArgumentException.ThrowIfNullOrEmpty(tag);
            FilterTag.ThrowIfInvalid(tag, nameof(tag));
            _tag = tag;
        }

        public override void Build(Builder dto)
        {
            var filterBuilder = new Builder(dto.Translations, dto.DefaultQueries, dto.IgnoreDefaultQueries, dto.DefaultRows);
            foreach (var query in Queries)
            {
                query.Build(filterBuilder);
            }

            dto.Sb.Append("fq=");
            dto.Sb.Append(AddTag(filterBuilder.Sb.ToString()));
        }

        // Solr only reads one {!...} block at the start, so a filter that already has one, like ParentWhich, gets the tag inside it.
        private string AddTag(string filter)
        {
            if (!filter.StartsWith(LocalParametersStart, StringComparison.Ordinal))
            {
                return $"{{!tag={_tag}}}{filter}";
            }

            var endOfType = filter.IndexOfAny(new[] { ' ', '}' }, LocalParametersStart.Length);
            return filter.Insert(endOfType, $" tag={_tag}");
        }
    }
}
