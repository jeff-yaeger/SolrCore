namespace SolrCore.QueryBuilder
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    /// <summary>Groups the results by a field's value, with the total number of groups.</summary>
    public class Group : MultiParameterQuery
    {
        private readonly string _fieldName;
        private readonly int _limit;

        /// <summary>Creates the grouping.</summary>
        /// <param name="fieldName">The property name, or the Solr field name.</param>
        /// <param name="limit">How many documents to return in each group.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is negative.</exception>
        public Group(string fieldName, int limit = 1)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            ArgumentOutOfRangeException.ThrowIfNegative(limit);
            _fieldName = fieldName;
            _limit = limit;
        }

        internal override IEnumerable<Query> GetParameters(Builder dto)
        {
            yield return new Parameter("group", "true");
            yield return new Parameter("group.field", GetFieldName(_fieldName, dto.Translations));
            yield return new Parameter("group.limit", _limit.ToString(CultureInfo.InvariantCulture));
            yield return new Parameter("group.ngroups", "true");
            // On SolrCloud, Solr only asks a shard for a group's documents if that shard ranked the group in its own top groups,
            // so a group could miss documents. Any facet request makes Solr ask every shard.
            yield return new Parameter("facet", "true");
        }
    }
}
