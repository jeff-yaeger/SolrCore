namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Linq.Expressions;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Facets;
    using Highlighting;
    using Models;
    using Repository;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    public sealed class SolrQuery<TKey, TEntity> where TEntity : class where TKey : IEquatable<TKey>
    {
        internal const int DefaultPageSize = 1000;
        private const string AllFields = "*";
        private const string IdField = "id";
        private const string ScoreField = "score";

        private readonly Facet[] _facets;
        private readonly FQ[] _filters;
        private readonly HighlightField[] _highlights;
        private readonly bool _ignoreDefaultQueries;
        private readonly ISolrRepository<TKey, TEntity> _repository;
        private readonly int? _rows;
        private readonly Query[] _searches;
        private readonly SortField[] _sortFields;
        private readonly int? _start;

        internal SolrQuery(ISolrRepository<TKey, TEntity> repository)
            : this(repository, Array.Empty<FQ>(), Array.Empty<Query>(), Array.Empty<SortField>(), Array.Empty<Facet>(), Array.Empty<HighlightField>(), start: null, rows: null, ignoreDefaultQueries: false)
        {
        }

        private SolrQuery(ISolrRepository<TKey, TEntity> repository, FQ[] filters, Query[] searches, SortField[] sortFields, Facet[] facets, HighlightField[] highlights, int? start, int? rows, bool ignoreDefaultQueries)
        {
            ArgumentNullException.ThrowIfNull(repository);
            _repository = repository;
            _filters = filters;
            _searches = searches;
            _sortFields = sortFields;
            _facets = facets;
            _highlights = highlights;
            _start = start;
            _rows = rows;
            _ignoreDefaultQueries = ignoreDefaultQueries;
        }

        public SolrQuery<TKey, TEntity> Where(Expression<Func<TEntity, bool>> predicate, string? tag = null)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            var filter = PredicateTranslator.Translate(predicate);
            return filter is AllQuery ? this : Where(filter, tag);
        }

        public SolrQuery<TKey, TEntity> Where(Query filter, string? tag = null)
        {
            ArgumentNullException.ThrowIfNull(filter);
            var filterQuery = tag == null ? new FQ(filter) : new TaggedFQ(tag, filter);
            return Copy(filters: [.. _filters, filterQuery]);
        }

        public SolrQuery<TKey, TEntity> Search(Expression<Func<TEntity, bool>> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            var query = PredicateTranslator.Translate(predicate);
            return query is AllQuery ? this : Search(query);
        }

        public SolrQuery<TKey, TEntity> Search(Query query)
        {
            ArgumentNullException.ThrowIfNull(query);
            return Copy(searches: [.. _searches, query]);
        }

        public SolrQuery<TKey, TEntity> SearchNearest<TValue>(Expression<Func<TEntity, TValue>> field, IReadOnlyList<float> vector, int topK = 10)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Search(new Knn(FieldPath.GetFieldName(field), vector, topK));
        }

        public SolrQuery<TKey, TEntity> OrderBy<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [CreateSortField(field, SortDirection.Asc)]);
        }

        public SolrQuery<TKey, TEntity> OrderByDescending<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [CreateSortField(field, SortDirection.Desc)]);
        }

        public SolrQuery<TKey, TEntity> ThenBy<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [.. _sortFields, CreateSortField(field, SortDirection.Asc)]);
        }

        public SolrQuery<TKey, TEntity> ThenByDescending<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [.. _sortFields, CreateSortField(field, SortDirection.Desc)]);
        }

        public SolrQuery<TKey, TEntity> Skip(int count)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            return Copy(start: count);
        }

        public SolrQuery<TKey, TEntity> Take(int count)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            return Copy(rows: count);
        }

        public SolrQuery<TKey, TEntity> IgnoreDefaultQueries()
        {
            return Copy(ignoreDefaultQueries: true);
        }

        public SolrQuery<TKey, TEntity> FacetBy<TValue>(Expression<Func<TEntity, TValue>> field, int limit = 10, string? excludeTag = null, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(FacetBuilder<TEntity>.CreateTermsFacet(field, limit, excludeTag, subFacets));
        }

        public SolrQuery<TKey, TEntity> FacetByRange<TValue>(Expression<Func<TEntity, TValue>> field, double start, double end, double gap, string? excludeTag = null, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(FacetBuilder<TEntity>.CreateRangeFacet(field, start, end, gap, excludeTag, subFacets));
        }

        public SolrQuery<TKey, TEntity> FacetByRange<TValue>(Expression<Func<TEntity, TValue>> field, DateTime start, DateTime end, string gap, string? excludeTag = null, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(FacetBuilder<TEntity>.CreateRangeFacet(field, start, end, gap, excludeTag, subFacets));
        }

        public SolrQuery<TKey, TEntity> FacetByQuery(string name, Expression<Func<TEntity, bool>> predicate, string? excludeTag = null, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(FacetBuilder<TEntity>.CreateQueryFacet(name, predicate, excludeTag, subFacets));
        }

        public SolrQuery<TKey, TEntity> FacetStat<TValue>(Expression<Func<TEntity, TValue>> field, FacetStatistic statistic, string? name = null, string? excludeTag = null)
        {
            return Facet(FacetBuilder<TEntity>.CreateStatFacet(field, statistic, name, excludeTag));
        }

        public SolrQuery<TKey, TEntity> Facet(Facet facet)
        {
            ArgumentNullException.ThrowIfNull(facet);
            Facets.Facet.ThrowIfNamesRepeat([.. _facets, facet], nameof(facet));
            return Copy(facets: [.. _facets, facet]);
        }

        public SolrQuery<TKey, TEntity> Highlight<TValue>(Expression<Func<TEntity, TValue>> field, int snippets = 1, int fragmentSize = 100)
        {
            ArgumentNullException.ThrowIfNull(field);
            var highlight = new HighlightField(FieldPath.GetFieldName(field), snippets, fragmentSize);
            return Copy(highlights: [.. _highlights.Where(existing => existing.FieldName != highlight.FieldName), highlight]);
        }

        public SolrGroupQuery<TKey, TEntity> GroupBy<TValue>(Expression<Func<TEntity, TValue>> field, int perGroup = 1)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new SolrGroupQuery<TKey, TEntity>(this, FieldPath.GetFieldName(field), perGroup);
        }

        internal ISolrRepository<TKey, TEntity> Repository
        {
            get
            {
                return _repository;
            }
        }

        internal Query GetDeleteQuery()
        {
            if (_start.HasValue || _rows.HasValue)
            {
                throw new InvalidOperationException("Skip and Take can't be used with DeleteAsync, because Solr deletes every match. Narrow the matches with Where instead.");
            }

            var clauses = _searches.Concat(_filters.SelectMany(filter => filter.FilterQueries)).ToArray();
            if (clauses.Length == 0)
            {
                throw new InvalidOperationException("DeleteAsync needs a Where or Search, so a query can't delete every document by accident. To delete every document, use DeleteAllAsync.");
            }

            return new AndOperator(clauses);
        }

        public QueryBuilder ToQueryBuilder()
        {
            return ToQueryBuilder(Array.Empty<IQuery>());
        }

        internal QueryBuilder ToQueryBuilder(params IQuery[] extraParameters)
        {
            var parameters = GetSearchAndFilters();
            if (_sortFields.Length > 0)
            {
                parameters.Add(new SortFields(_sortFields));
            }

            if (_start.HasValue)
            {
                parameters.Add(new Start(_start.Value));
            }

            if (_rows.HasValue)
            {
                parameters.Add(new Rows(_rows.Value));
            }

            if (_facets.Length > 0)
            {
                parameters.Add(new JsonFacet(_facets));
            }

            if (_highlights.Length > 0)
            {
                parameters.Add(new HL(_highlights));
            }

            parameters.AddRange(extraParameters);
            return new QueryBuilder(parameters.ToArray());
        }

        public async Task<SolrResponse<TEntity>> ToResponseAsync(CancellationToken cancellationToken = default)
        {
            return await GetAsync(ToQueryBuilder(), cancellationToken).ConfigureAwait(false);
        }

        public async Task<List<TEntity>> ToListAsync(CancellationToken cancellationToken = default)
        {
            var response = await ToResponseAsync(cancellationToken).ConfigureAwait(false);
            return response.Response.Docs;
        }

        public async Task<TEntity?> FirstOrDefaultAsync(CancellationToken cancellationToken = default)
        {
            var firstPage = await Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
            return firstPage.FirstOrDefault();
        }

        public async Task<long> CountAsync(CancellationToken cancellationToken = default)
        {
            var response = await Take(0).ToResponseAsync(cancellationToken).ConfigureAwait(false);
            return response.Response.NumFound;
        }

        public async Task<bool> AnyAsync(CancellationToken cancellationToken = default)
        {
            var count = await CountAsync(cancellationToken).ConfigureAwait(false);
            return count > 0;
        }

        public IAsyncEnumerable<TEntity> AsAsyncEnumerable(int pageSize = DefaultPageSize, CancellationToken cancellationToken = default)
        {
            return AsAsyncEnumerable(pageSize, Array.Empty<IQuery>(), cancellationToken);
        }

        public SolrSelectQuery<TKey, TEntity, TResult> Select<TResult>(Expression<Func<TEntity, TResult>> selector)
        {
            ArgumentNullException.ThrowIfNull(selector);
            return new SolrSelectQuery<TKey, TEntity, TResult>(this, selector.Compile(), SelectedFields.Find(selector));
        }

        public async Task<List<ScoredDocument<TEntity>>> ToScoredListAsync(CancellationToken cancellationToken = default)
        {
            var query = ToQueryBuilder(new FL(new Fields(AllFields, ScoreField)));
            var response = await _repository.GetAsync<ScoredDocument<TEntity>>(query, _ignoreDefaultQueries, cancellationToken).ConfigureAwait(false);
            return response.Response.Docs;
        }

        internal IAsyncEnumerable<TEntity> AsAsyncEnumerable(int pageSize, IQuery[] extraParameters, CancellationToken cancellationToken)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
            if (_start > 0)
            {
                throw new InvalidOperationException("Skip can't be used with AsAsyncEnumerable, because Solr's cursor paging always starts at the first result. Narrow the results with Where instead.");
            }

            return ReadAllPagesAsync(pageSize, extraParameters, cancellationToken);
        }

        internal async Task<SolrResponse<TEntity>> GetAsync(QueryBuilder query, CancellationToken cancellationToken)
        {
            return await _repository.GetAsync(query, _ignoreDefaultQueries, cancellationToken).ConfigureAwait(false);
        }

        private async IAsyncEnumerable<TEntity> ReadAllPagesAsync(int pageSize, IQuery[] extraParameters, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var sort = new SortFields(GetCursorSortFields());
            var remaining = _rows ?? int.MaxValue;
            var cursorMark = CursorMark.Start;
            while (remaining > 0)
            {
                var rows = Math.Min(pageSize, remaining);
                var parameters = GetSearchAndFilters();
                parameters.Add(sort);
                parameters.Add(new Rows(rows));
                parameters.Add(new CursorMark(cursorMark));
                parameters.AddRange(extraParameters);

                var response = await _repository.GetAsync(new QueryBuilder(parameters.ToArray()), _ignoreDefaultQueries, cancellationToken).ConfigureAwait(false);
                foreach (var document in response.Response.Docs)
                {
                    yield return document;
                }

                remaining -= response.Response.Docs.Count;
                var nextCursorMark = response.NextCursorMark;
                if (response.Response.Docs.Count < rows || nextCursorMark == null || nextCursorMark == cursorMark)
                {
                    yield break;
                }

                cursorMark = nextCursorMark;
            }
        }

        private static SortField CreateSortField(LambdaExpression field, SortDirection direction)
        {
            var fieldName = FieldPath.GetFieldName(field);
            return new SortField(fieldName, direction, CanBeMissing: fieldName != IdField && FieldPath.CanBeNull(field));
        }

        // A cursor resumes after the sort values of the last document, so the sort has to end on the unique id or documents with equal values would be skipped or repeated.
        private SortField[] GetCursorSortFields()
        {
            if (_sortFields.Any(field => field.FieldName == IdField))
            {
                return _sortFields;
            }

            if (_sortFields.Length == 0)
            {
                return [new SortField(ScoreField, SortDirection.Desc), new SortField(IdField, SortDirection.Asc)];
            }

            return [.. _sortFields, new SortField(IdField, SortDirection.Asc)];
        }

        private List<IQuery> GetSearchAndFilters()
        {
            var parameters = new List<IQuery>();
            if (_searches.Length > 0)
            {
                parameters.Add(new Q(_searches.Length == 1 ? _searches[0] : new AndOperator(_searches)));
            }

            parameters.AddRange(_filters);
            return parameters;
        }

        private SolrQuery<TKey, TEntity> Copy(FQ[]? filters = null, Query[]? searches = null, SortField[]? sortFields = null, Facet[]? facets = null, HighlightField[]? highlights = null, int? start = null, int? rows = null, bool? ignoreDefaultQueries = null)
        {
            return new SolrQuery<TKey, TEntity>(
                _repository,
                filters ?? _filters,
                searches ?? _searches,
                sortFields ?? _sortFields,
                facets ?? _facets,
                highlights ?? _highlights,
                start ?? _start,
                rows ?? _rows,
                ignoreDefaultQueries ?? _ignoreDefaultQueries);
        }
    }
}
