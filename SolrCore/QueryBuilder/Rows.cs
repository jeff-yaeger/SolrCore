namespace SolrCore.QueryBuilder
{
    using System;

    /// <summary>How many documents to return, Solr's <c>rows</c> parameter. Without it, the repository's default rows are used.</summary>
    public class Rows : Query
    {
        private readonly int _rows;

        /// <summary>Creates the parameter.</summary>
        /// <param name="rows">How many documents to return. 0 returns only counts and facets.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="rows"/> is negative.</exception>
        public Rows(int rows)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(rows);
            _rows = rows;
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return $"rows={_rows}";
        }
    }
}