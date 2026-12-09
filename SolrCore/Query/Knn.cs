namespace SolrCore.Query
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using QueryBuilder;

    /// <summary>Finds the documents whose vector field is nearest to a vector, Solr's <c>{!knn}</c> query.</summary>
    public class Knn : Query
    {
        private readonly string _fieldName;
        private readonly int _topK;
        private readonly float[] _vector;

        /// <summary>Creates the query.</summary>
        /// <param name="fieldName">The property name, or the Solr field name.</param>
        /// <param name="vector">The vector to compare with.</param>
        /// <param name="topK">How many nearest documents to find.</param>
        /// <exception cref="ArgumentException">The vector is empty or has a value that isn't a finite number.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="topK"/> isn't positive.</exception>
        public Knn(string fieldName, IReadOnlyList<float> vector, int topK = 10)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            ArgumentNullException.ThrowIfNull(vector);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(topK);
            if (vector.Count == 0 || vector.Any(value => !float.IsFinite(value)))
            {
                throw new ArgumentException("The vector needs at least one value, and every value must be a finite number.", nameof(vector));
            }

            _fieldName = fieldName;
            _vector = vector.ToArray();
            _topK = topK;
        }

        // The vector goes in v= rather than after the braces, so the query still works when it's combined with other clauses.
        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            var values = string.Join(",", _vector.Select(value => value.ToString("R", CultureInfo.InvariantCulture)));
            return $"{{!knn f={GetFieldName(_fieldName, dto.Translations)} topK={_topK.ToString(CultureInfo.InvariantCulture)} v='[{values}]'}}";
        }
    }
}
