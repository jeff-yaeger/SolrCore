namespace SolrCore.QueryBuilder
{
    using System;
    using System.Linq;
    using Models;

    public class Q : Query
    {
        private readonly Query _query;

        public Q(Query query)
        {
            _query = query;
        }

        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        public override void Build(Builder dto)
        {
            dto.Sb.Append("q=");
            var orDefaultQueries = GetOrDefaultQueries(dto);
            if (orDefaultQueries.Length == 0)
            {
                _query.Build(dto);
                return;
            }

            Query newQuery = new GroupedQuery(_query);
            foreach (var defaultQuery in orDefaultQueries)
            {
                newQuery = newQuery.Or(defaultQuery.Query);
            }

            newQuery.Build(dto);
        }

        private static DefaultQuery[] GetOrDefaultQueries(Builder dto)
        {
            if (dto.IgnoreDefaultQueries || dto.DefaultQueries == null)
            {
                return Array.Empty<DefaultQuery>();
            }

            return dto.DefaultQueries.Where(defaultQuery => defaultQuery.Operator == QueryOperator.Or).ToArray();
        }
    }
}