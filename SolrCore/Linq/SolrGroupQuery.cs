namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Grouping;
    using Models;
    using SolrCore.QueryBuilder;

    public sealed class SolrGroupQuery<TKey, TEntity> where TEntity : class where TKey : IEquatable<TKey>
    {
        private readonly string _fieldName;
        private readonly int _perGroup;
        private readonly SolrQuery<TKey, TEntity> _query;

        internal SolrGroupQuery(SolrQuery<TKey, TEntity> query, string fieldName, int perGroup)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(perGroup);
            _query = query;
            _fieldName = fieldName;
            _perGroup = perGroup;
        }

        public SolrGroupQuery<TKey, TEntity> Skip(int groups)
        {
            return new SolrGroupQuery<TKey, TEntity>(_query.Skip(groups), _fieldName, _perGroup);
        }

        public SolrGroupQuery<TKey, TEntity> Take(int groups)
        {
            return new SolrGroupQuery<TKey, TEntity>(_query.Take(groups), _fieldName, _perGroup);
        }

        public QueryBuilder ToQueryBuilder()
        {
            return _query.ToQueryBuilder(new Group(_fieldName, _perGroup));
        }

        public async Task<SolrResponse<TEntity>> ToResponseAsync(CancellationToken cancellationToken = default)
        {
            return await _query.GetAsync(ToQueryBuilder(), cancellationToken).ConfigureAwait(false);
        }

        public async Task<List<DocumentGroup<TEntity>>> ToListAsync(CancellationToken cancellationToken = default)
        {
            var response = await ToResponseAsync(cancellationToken).ConfigureAwait(false);
            return response.GetGroups(_fieldName).Groups;
        }

        public async Task<long> CountAsync(CancellationToken cancellationToken = default)
        {
            var response = await Take(0).ToResponseAsync(cancellationToken).ConfigureAwait(false);
            return response.GetGroups(_fieldName).GroupCount ?? 0;
        }
    }
}
