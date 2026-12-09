namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Grouping;
    using Models;
    using SolrCore.QueryBuilder;

    /// <summary>A LINQ search that groups the matches by a property's value. Start one with <c>GroupBy</c>.</summary>
    /// <typeparam name="TKey">The type of the document id.</typeparam>
    /// <typeparam name="TEntity">The document class.</typeparam>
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

        /// <summary>Skips the first groups.</summary>
        /// <param name="groups">How many groups to skip.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrGroupQuery<TKey, TEntity> Skip(int groups)
        {
            return new SolrGroupQuery<TKey, TEntity>(_query.Skip(groups), _fieldName, _perGroup);
        }

        /// <summary>Returns at most this many groups.</summary>
        /// <param name="groups">How many groups to return.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrGroupQuery<TKey, TEntity> Take(int groups)
        {
            return new SolrGroupQuery<TKey, TEntity>(_query.Take(groups), _fieldName, _perGroup);
        }

        /// <summary>Builds the search without running it.</summary>
        /// <returns>The search.</returns>
        public QueryBuilder ToQueryBuilder()
        {
            return _query.ToQueryBuilder(new Group(_fieldName, _perGroup));
        }

        /// <summary>Runs the search and returns everything Solr sent back.</summary>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The response. Read the groups with <c>GetGroups</c>.</returns>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<SolrResponse<TEntity>> ToResponseAsync(CancellationToken cancellationToken = default)
        {
            return await _query.GetAsync(ToQueryBuilder(), cancellationToken).ConfigureAwait(false);
        }

        /// <summary>Runs the search and returns the groups.</summary>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The groups, each with its value and documents.</returns>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<List<DocumentGroup<TEntity>>> ToListAsync(CancellationToken cancellationToken = default)
        {
            var response = await ToResponseAsync(cancellationToken).ConfigureAwait(false);
            return response.GetGroups(_fieldName).Groups;
        }

        /// <summary>Counts the groups without returning any.</summary>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>How many groups there are.</returns>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<long> CountAsync(CancellationToken cancellationToken = default)
        {
            var response = await Take(0).ToResponseAsync(cancellationToken).ConfigureAwait(false);
            return response.GetGroups(_fieldName).GroupCount ?? 0;
        }
    }
}
