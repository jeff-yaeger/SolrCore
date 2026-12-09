namespace SolrCore.QueryBuilder
{
    using System;

    /// <summary>How many matching documents to skip, Solr's <c>start</c> parameter.</summary>
    public class Start : Query
    {
        private readonly int _start;

        /// <summary>Creates the parameter.</summary>
        /// <param name="start">How many documents to skip.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> is negative.</exception>
        public Start(int start = 0)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(start);
            _start = start;
        }

        internal int Value => _start;

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return $"start={_start}";
        }
    }
}