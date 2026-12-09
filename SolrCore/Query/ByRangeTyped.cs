namespace SolrCore.Query
{
    using System.Diagnostics.CodeAnalysis;
    using System;
    using Models;
    using QueryBuilder;

    /// <summary>Matches documents where a field is in a range, ends included: <c>price_d:["10" TO "20"]</c>.</summary>
    /// <typeparam name="T">The document class whose property names can be used.</typeparam>
    public class ByRange<[DynamicallyAccessedMembers(DocumentMembers.Document)] T> : Query where T : SolrEntity<T>
    {
        private readonly object? _end;
        private readonly string _name;
        private readonly object? _start;

        /// <summary>Creates the clause.</summary>
        /// <param name="name">The property name, or the Solr field name.</param>
        /// <param name="start">The lowest value, or null for no lower end.</param>
        /// <param name="end">The highest value, or null for no upper end.</param>
        /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
        public ByRange(string name, object? start, object? end)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            _name = GetFieldName(name, SolrEntity<T>.Translations);
            _start = start;
            _end = end;
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return $"{_name}:[{QueryValue.RangeBound(_start)} TO {QueryValue.RangeBound(_end)}]";
        }
    }
}
