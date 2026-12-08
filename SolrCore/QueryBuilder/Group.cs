namespace SolrCore.QueryBuilder
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    public class Group : MultiParameterQuery
    {
        private readonly string _fieldName;
        private readonly int _limit;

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
        }
    }
}
