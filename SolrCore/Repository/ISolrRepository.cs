namespace SolrCore.Repository
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Models;
    using Query;
    using QueryBuilder;

    public interface ISolrRepository<TKey, TEntity> where TEntity : class where TKey : IEquatable<TKey>
    {
        Task<bool> AddAsync(TEntity item, bool commit = true, CancellationToken cancellationToken = default);
        Task<bool> AddRangeAsync(IEnumerable<TEntity> items, bool commit = true, CancellationToken cancellationToken = default);
        Task<SolrResponse<TEntity>> GetAsync(IQuery query, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default);
        Task<SolrResponse<TResult>> GetAsync<TResult>(IQuery query, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default) where TResult : class;
        Task<bool> UpdateAsync(TEntity item, bool commit = true, CancellationToken cancellationToken = default);
        Task<bool> UpdateAsync<TUpdate>(TUpdate item, bool commit = true, CancellationToken cancellationToken = default) where TUpdate : class;
        Task<bool> UpdateRangeAsync(IEnumerable<TEntity> items, bool commit = true, CancellationToken cancellationToken = default);
        Task<bool> UpdateRangeAsync<TUpdate>(IEnumerable<TUpdate> items, bool commit = true, CancellationToken cancellationToken = default) where TUpdate : class;
        Task<bool> DeleteAsync<TDelete>(TKey id, bool commit = true, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new();
        Task<bool> DeleteAsync<TDelete>(Query query, bool commit = true, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new();
        Task<bool> DeleteAllAsync<TDelete>(bool commit = true, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new();
    }
}
