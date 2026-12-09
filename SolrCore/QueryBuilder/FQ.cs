namespace SolrCore.QueryBuilder
{
    using System.Collections.Generic;
    using SolrCore.Query;

    /// <summary>A filter, Solr's <c>fq</c> parameter. It narrows the results without changing scores, and Solr caches it.</summary>
    public class FQ : Query
    {
        private readonly IQuery[] _queries;

        /// <summary>Creates the filter.</summary>
        /// <param name="queries">The filter's clauses, written one after another.</param>
        public FQ(params IQuery[] queries)
        {
            _queries = queries;
        }

        /// <summary>The filter's clauses.</summary>
        protected IReadOnlyList<IQuery> Queries
        {
            get
            {
                return _queries;
            }
        }

        internal IReadOnlyList<IQuery> FilterQueries
        {
            get
            {
                return _queries;
            }
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            dto.Sb.Append("fq=");
            foreach (var query in _queries)
            {
                query.Build(dto);
            }
        }
    }
}
