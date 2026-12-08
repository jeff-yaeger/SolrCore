namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Linq.Expressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Models;
    using Repository;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    public sealed class SolrQuery<TKey, TEntity> where TEntity : class where TKey : IEquatable<TKey>
    {
        private readonly Query[] _filters;
        private readonly bool _ignoreDefaultQueries;
        private readonly ISolrRepository<TKey, TEntity> _repository;
        private readonly int? _rows;
        private readonly Query[] _searches;
        private readonly SortField[] _sortFields;
        private readonly int? _start;

        internal SolrQuery(ISolrRepository<TKey, TEntity> repository)
            : this(repository, Array.Empty<Query>(), Array.Empty<Query>(), Array.Empty<SortField>(), start: null, rows: null, ignoreDefaultQueries: false)
        {
        }

        private SolrQuery(ISolrRepository<TKey, TEntity> repository, Query[] filters, Query[] searches, SortField[] sortFields, int? start, int? rows, bool ignoreDefaultQueries)
        {
            ArgumentNullException.ThrowIfNull(repository);
            _repository = repository;
            _filters = filters;
            _searches = searches;
            _sortFields = sortFields;
            _start = start;
            _rows = rows;
            _ignoreDefaultQueries = ignoreDefaultQueries;
        }

        public SolrQuery<TKey, TEntity> Where(Expression<Func<TEntity, bool>> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            var filter = PredicateTranslator.Translate(predicate);
            return filter is AllQuery ? this : Where(filter);
        }

        public SolrQuery<TKey, TEntity> Where(Query filter)
        {
            ArgumentNullException.ThrowIfNull(filter);
            return Copy(filters: [.. _filters, filter]);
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

        public SolrQuery<TKey, TEntity> OrderBy<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [new SortField(FieldPath.GetFieldName(field), SortDirection.Asc)]);
        }

        public SolrQuery<TKey, TEntity> OrderByDescending<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [new SortField(FieldPath.GetFieldName(field), SortDirection.Desc)]);
        }

        public SolrQuery<TKey, TEntity> ThenBy<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [.. _sortFields, new SortField(FieldPath.GetFieldName(field), SortDirection.Asc)]);
        }

        public SolrQuery<TKey, TEntity> ThenByDescending<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [.. _sortFields, new SortField(FieldPath.GetFieldName(field), SortDirection.Desc)]);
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

        public QueryBuilder ToQueryBuilder()
        {
            var parameters = new List<IQuery>();
            if (_searches.Length > 0)
            {
                parameters.Add(new Q(_searches.Length == 1 ? _searches[0] : new AndOperator(_searches)));
            }

            parameters.AddRange(_filters.Select(filter => new FQ(filter)));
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

            return new QueryBuilder(parameters.ToArray());
        }

        public async Task<SolrResponse<TEntity>> ToResponseAsync(CancellationToken cancellationToken = default)
        {
            return await _repository.GetAsync(ToQueryBuilder(), _ignoreDefaultQueries, cancellationToken).ConfigureAwait(false);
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

        private SolrQuery<TKey, TEntity> Copy(Query[]? filters = null, Query[]? searches = null, SortField[]? sortFields = null, int? start = null, int? rows = null, bool? ignoreDefaultQueries = null)
        {
            return new SolrQuery<TKey, TEntity>(
                _repository,
                filters ?? _filters,
                searches ?? _searches,
                sortFields ?? _sortFields,
                start ?? _start,
                rows ?? _rows,
                ignoreDefaultQueries ?? _ignoreDefaultQueries);
        }
    }
}
