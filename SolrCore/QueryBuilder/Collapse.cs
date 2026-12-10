namespace SolrCore.QueryBuilder
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using SolrCore.Linq;
    using SolrCore.Query;

    /// <summary>
    /// Keeps one document for each value of a field, like one product for each model. The results are ordinary documents, so paging, sorting, facets and
    /// highlighting work on the kept ones. Read the documents collapsed into each kept one with <c>GetCollapsed</c>.
    /// On SolrCloud, every document with the same value has to be on the same shard.
    /// </summary>
    public class Collapse : MultiParameterQuery
    {
        private const string IdField = "id";
        private const string MostRelevantFirst = "score desc";

        private readonly string _fieldName;
        private readonly int _includeCollapsed;
        private readonly IReadOnlyList<SortField>? _keepFirstFields;
        private readonly IReadOnlyList<IChildSort> _keepFirstSorts;
        private readonly CollapseMissing _missing;

        /// <summary>Creates the collapse.</summary>
        /// <param name="fieldName">The property name, or the Solr field name. Solr collapses on a single-value string, int or float field.</param>
        /// <param name="keepFirst">
        /// <see cref="Sort"/> or <see cref="Sort{T}"/> pieces that pick which document is kept: the first one in this order. Leave it out to keep the most relevant.
        /// </param>
        /// <param name="missing">What to do with documents that have no value in the field.</param>
        /// <param name="includeCollapsed">How many of the collapsed documents to return for each kept one, in the same order. 0 returns none.</param>
        /// <exception cref="ArgumentException">A piece in <paramref name="keepFirst"/> isn't a sort.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="includeCollapsed"/> is negative.</exception>
        public Collapse(string fieldName, IEnumerable<IQuery>? keepFirst = null, CollapseMissing missing = CollapseMissing.KeepEach, int includeCollapsed = 0)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            ArgumentOutOfRangeException.ThrowIfNegative(includeCollapsed);
            var sorts = keepFirst?.ToArray() ?? Array.Empty<IQuery>();
            if (sorts.Any(sort => sort is not IChildSort))
            {
                throw new ArgumentException("Pick the kept document with Sort pieces only.", nameof(keepFirst));
            }

            _fieldName = fieldName;
            _keepFirstSorts = sorts.Cast<IChildSort>().ToArray();
            _missing = missing;
            _includeCollapsed = includeCollapsed;
        }

        internal Collapse(string fieldName, IReadOnlyList<SortField> keepFirst, CollapseMissing missing, int includeCollapsed)
        {
            _fieldName = fieldName;
            _keepFirstFields = keepFirst;
            _keepFirstSorts = Array.Empty<IChildSort>();
            _missing = missing;
            _includeCollapsed = includeCollapsed;
        }

        internal override IEnumerable<Query> GetParameters(Builder dto)
        {
            var keepFirst = GetKeepFirstOrder(dto);
            var fieldName = GetFieldName(_fieldName, dto.Translations);
            yield return new Parameter("fq", $"{{!collapse field={fieldName} sort='{keepFirst}' nullPolicy={GetNullPolicy()}}}");
            if (_includeCollapsed == 0)
            {
                yield break;
            }

            yield return new Parameter("expand", "true");
            yield return new Parameter("expand.rows", _includeCollapsed.ToString(CultureInfo.InvariantCulture));
            yield return new Parameter("expand.sort", keepFirst);
            if (_missing == CollapseMissing.KeepOne)
            {
                yield return new Parameter("expand.nullGroup", "true");
            }
        }

        // Without a last sort on the id, Solr keeps whichever tied document it reaches first, which can change after documents are added or merged.
        private string GetKeepFirstOrder(Builder dto)
        {
            var fields = _keepFirstFields ?? _keepFirstSorts.Select(sort => sort.GetSortField(dto)).ToArray();
            var clauses = fields.Count == 0 ? MostRelevantFirst : SortFields.RenderClauses(fields);
            return fields.Any(field => field.FieldName == IdField) ? clauses : $"{clauses},{IdField} asc";
        }

        private string GetNullPolicy()
        {
            return _missing switch
            {
                CollapseMissing.KeepOne => "collapse",
                CollapseMissing.LeaveOut => "ignore",
                _ => "expand"
            };
        }
    }
}
