namespace SolrCore.Query
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using QueryBuilder;

    public class Knn : Query
    {
        private readonly string _fieldName;
        private readonly int _topK;
        private readonly float[] _vector;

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
        public override string Render(Builder dto)
        {
            var values = string.Join(",", _vector.Select(value => value.ToString("R", CultureInfo.InvariantCulture)));
            return $"{{!knn f={GetFieldName(_fieldName, dto.Translations)} topK={_topK.ToString(CultureInfo.InvariantCulture)} v='[{values}]'}}";
        }
    }
}
