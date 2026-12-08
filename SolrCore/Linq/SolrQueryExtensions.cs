namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq.Expressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Models;
    using Repository;
    using SolrCore.QueryBuilder;

    public static class SolrQueryExtensions
    {
        // DeleteAsync is an extension because the repository can only delete types it can create, which SolrQuery itself doesn't require.
        public static async Task DeleteAsync<TKey, TEntity>(this SolrQuery<TKey, TEntity> query, SolrCommit? commit = null, CancellationToken cancellationToken = default)
            where TEntity : class, ISolrDocument<TKey>, new() where TKey : IEquatable<TKey>
        {
            ArgumentNullException.ThrowIfNull(query);
            await query.Repository.DeleteAsync<TEntity>(query.GetDeleteQuery(), commit, cancellationToken).ConfigureAwait(false);
        }

        public static SolrQuery<TKey, TEntity> Query<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return new SolrQuery<TKey, TEntity>(repository);
        }

        public static SolrQuery<TKey, TEntity> Where<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, bool>> predicate, string? tag = null)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().Where(predicate, tag);
        }

        public static SolrQuery<TKey, TEntity> Where<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository, Query filter, string? tag = null)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().Where(filter, tag);
        }

        public static SolrQuery<TKey, TEntity> Search<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, bool>> predicate)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().Search(predicate);
        }

        public static SolrQuery<TKey, TEntity> Search<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository, Query query)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().Search(query);
        }

        public static SolrQuery<TKey, TEntity> SearchNearest<TKey, TEntity, TValue>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, TValue>> field, IReadOnlyList<float> vector, int topK = 10)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().SearchNearest(field, vector, topK);
        }

        public static SolrSelectQuery<TKey, TEntity, TResult> Select<TKey, TEntity, TResult>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, TResult>> selector)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().Select(selector);
        }

        public static SolrQuery<TKey, TEntity> OrderBy<TKey, TEntity, TValue>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, TValue>> field)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().OrderBy(field);
        }

        public static SolrQuery<TKey, TEntity> OrderByDescending<TKey, TEntity, TValue>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, TValue>> field)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().OrderByDescending(field);
        }

        public static IAsyncEnumerable<TEntity> AsAsyncEnumerable<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository, CancellationToken cancellationToken = default)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().AsAsyncEnumerable(cancellationToken: cancellationToken);
        }

        public static SolrQuery<TKey, TEntity> IgnoreDefaultQueries<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().IgnoreDefaultQueries();
        }
    }
}
