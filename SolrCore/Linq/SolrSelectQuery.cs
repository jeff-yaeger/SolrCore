namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    /// <summary>A LINQ search that returns something made from each document. Start one with <c>Select</c>.</summary>
    /// <typeparam name="TKey">The type of the document id.</typeparam>
    /// <typeparam name="TEntity">The document class.</typeparam>
    /// <typeparam name="TResult">What the selector makes.</typeparam>
    public sealed class SolrSelectQuery<TKey, TEntity, TResult> where TEntity : class where TKey : IEquatable<TKey>
    {
        private const string IdField = "id";

        private readonly string[]? _fieldNames;
        private readonly SolrQuery<TKey, TEntity> _query;
        private readonly Func<TEntity, TResult> _selector;

        internal SolrSelectQuery(SolrQuery<TKey, TEntity> query, Func<TEntity, TResult> selector, string[]? fieldNames)
        {
            _query = query;
            _selector = selector;
            _fieldNames = fieldNames;
        }

        /// <summary>Skips the first matches.</summary>
        /// <param name="count">How many to skip.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrSelectQuery<TKey, TEntity, TResult> Skip(int count)
        {
            return new SolrSelectQuery<TKey, TEntity, TResult>(_query.Skip(count), _selector, _fieldNames);
        }

        /// <summary>Returns at most this many matches.</summary>
        /// <param name="count">How many to return.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrSelectQuery<TKey, TEntity, TResult> Take(int count)
        {
            return new SolrSelectQuery<TKey, TEntity, TResult>(_query.Take(count), _selector, _fieldNames);
        }

        /// <summary>Builds the search without running it.</summary>
        /// <returns>The search.</returns>
        public QueryBuilder ToQueryBuilder()
        {
            return _query.ToQueryBuilder(GetFieldList());
        }

        /// <summary>Runs the search and returns the results.</summary>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The results.</returns>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<List<TResult>> ToListAsync(CancellationToken cancellationToken = default)
        {
            var response = await _query.GetAsync(ToQueryBuilder(), cancellationToken).ConfigureAwait(false);
            return response.Response.Docs.Select(_selector).ToList();
        }

        /// <summary>Runs the search for one result.</summary>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The first result, or the default when nothing matches.</returns>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<TResult?> FirstOrDefaultAsync(CancellationToken cancellationToken = default)
        {
            var firstPage = await Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
            return firstPage.FirstOrDefault();
        }

        /// <summary>Reads every match, a page at a time, with Solr's cursor paging. Take limits the total.</summary>
        /// <param name="pageSize">How many documents to ask for in each request.</param>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The results, read as they're needed.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageSize"/> isn't positive.</exception>
        /// <exception cref="InvalidOperationException">The query uses Skip, which cursor paging can't do.</exception>
        public IAsyncEnumerable<TResult> AsAsyncEnumerable(int pageSize = SolrQuery<TKey, TEntity>.DefaultPageSize, CancellationToken cancellationToken = default)
        {
            var documents = _query.AsAsyncEnumerable(pageSize, GetFieldList(), cancellationToken);
            return SelectAllAsync(documents, cancellationToken);
        }

        private async IAsyncEnumerable<TResult> SelectAllAsync(IAsyncEnumerable<TEntity> documents, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var document in documents.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                yield return _selector(document);
            }
        }

        private IQuery[] GetFieldList()
        {
            if (_fieldNames == null)
            {
                return Array.Empty<IQuery>();
            }

            var fieldNames = _fieldNames.Length == 0 ? new[] { IdField } : (string[])_fieldNames.Clone();
            return new IQuery[] { new FL(new Fields(fieldNames)) };
        }
    }
}
