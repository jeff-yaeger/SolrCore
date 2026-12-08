namespace SolrCore.Repository
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Models;
    using QueryBuilder;

    public interface ISolrRepository<TKey, TEntity> where TEntity : class where TKey : IEquatable<TKey>
    {
        Task AddAsync(TEntity item, SolrCommit? commit = null, CancellationToken cancellationToken = default);
        Task AddRangeAsync(IEnumerable<TEntity> items, SolrCommit? commit = null, CancellationToken cancellationToken = default);
        Task<SolrResponse<TEntity>> GetAsync(QueryBuilder query, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default);
        Task<SolrResponse<TResult>> GetAsync<TResult>(QueryBuilder query, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default) where TResult : class;
        Task UpdateAsync(TEntity item, SolrCommit? commit = null, CancellationToken cancellationToken = default);
        Task UpdateAsync<TUpdate>(TUpdate item, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TUpdate : class;
        Task UpdateRangeAsync(IEnumerable<TEntity> items, SolrCommit? commit = null, CancellationToken cancellationToken = default);
        Task UpdateRangeAsync<TUpdate>(IEnumerable<TUpdate> items, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TUpdate : class;
        Task DeleteAsync<TDelete>(TKey id, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new();
        Task DeleteAsync<TDelete>(Query query, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new();
        Task DeleteAllAsync<TDelete>(SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new();
        Task<SolrResponse<TEntity>> GetByIdAsync(string id, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default);
        Task<SolrResponse<TResult>> GetByIdAsync<TResult>(string id, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default) where TResult : class;
    }
}
