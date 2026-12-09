namespace SolrCore.Query
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Linq;
    using QueryBuilder;

    /// <summary>
    /// Finds the documents most like one document, by the words they share in text fields. This is Solr's <c>{!mlt}</c> query.
    /// The document itself isn't returned, and the best matches come first.
    /// </summary>
    /// <remarks>Solr returns an error, thrown as <see cref="SolrException"/>, when no document has the id.</remarks>
    public class MoreLikeThis : Query
    {
        private readonly string[] _fieldNames;
        private readonly string _id;
        private readonly int _minimumDocumentFrequency;
        private readonly int _minimumTermFrequency;

        /// <summary>Creates the query.</summary>
        /// <param name="id">The id of the document to compare with.</param>
        /// <param name="fieldNames">The text fields to compare, as property names or Solr field names.</param>
        /// <param name="minimumTermFrequency">How many times a word must appear in the document to be used. Solr's own default of 2 finds nothing in short text.</param>
        /// <param name="minimumDocumentFrequency">How many documents a word must appear in to be used. Solr's own default of 5 finds nothing in small cores.</param>
        /// <exception cref="ArgumentException">There are no field names, or one is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="minimumTermFrequency"/> or <paramref name="minimumDocumentFrequency"/> isn't positive.</exception>
        public MoreLikeThis(object id, IEnumerable<string> fieldNames, int minimumTermFrequency = 1, int minimumDocumentFrequency = 1)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(fieldNames);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumTermFrequency);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumDocumentFrequency);
            _fieldNames = fieldNames.ToArray();
            if (_fieldNames.Length == 0 || _fieldNames.Any(string.IsNullOrEmpty))
            {
                throw new ArgumentException("Give at least one field name, and no empty ones.", nameof(fieldNames));
            }

            _id = QueryValue.Format(id);
            _minimumTermFrequency = minimumTermFrequency;
            _minimumDocumentFrequency = minimumDocumentFrequency;
        }

        // The id goes in v= rather than after the braces, so the query still works when it's combined with other clauses.
        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            var fields = string.Join(",", _fieldNames.Select(fieldName => GetFieldName(fieldName, dto.Translations)));
            var termFrequency = _minimumTermFrequency.ToString(CultureInfo.InvariantCulture);
            var documentFrequency = _minimumDocumentFrequency.ToString(CultureInfo.InvariantCulture);
            return $"{{!mlt qf={fields} mintf={termFrequency} mindf={documentFrequency} v='{ChildMatchQuery.EscapeForSingleQuotes(_id)}'}}";
        }
    }
}
