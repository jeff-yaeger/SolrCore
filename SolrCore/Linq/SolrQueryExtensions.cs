namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq.Expressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Models;
    using Repository;
    using SolrCore.QueryBuilder;

    /// <summary>Starts LINQ searches from a repository, and deletes what a LINQ search matches.</summary>
    public static class SolrQueryExtensions
    {
        // DeleteAsync is an extension because the repository can only delete types it can create, which SolrQuery itself doesn't require.
        /// <summary>
        /// Deletes every document the query matches, the same way as the repository's <c>DeleteAsync(query)</c>: soft-delete types are marked inactive,
        /// and other types are removed along with their nested documents.
        /// </summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <param name="query">The documents to delete.</param>
        /// <param name="commit">When Solr makes the change searchable. Leave it null to use the repository's default commit.</param>
        /// <param name="cancellationToken">Cancels the delete.</param>
        /// <returns>A task that completes when Solr has accepted the delete.</returns>
        /// <exception cref="InvalidOperationException">The query has no Where or Search, which would delete every document, or uses Skip or Take, which Solr can't apply to a delete.</exception>
        /// <exception cref="SolrException">Solr rejected the delete.</exception>
        public static async Task DeleteAsync<TKey, [DynamicallyAccessedMembers(DocumentMembers.Document)] TEntity>(this SolrQuery<TKey, TEntity> query, SolrCommit? commit = null, CancellationToken cancellationToken = default)
            where TEntity : class, ISolrDocument<TKey>, new() where TKey : IEquatable<TKey>
        {
            ArgumentNullException.ThrowIfNull(query);
            await query.Repository.DeleteAsync<TEntity>(query.GetDeleteQuery(), commit, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>Starts a LINQ search that matches every document.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <returns>A new query.</returns>
        public static SolrQuery<TKey, TEntity> Query<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return new SolrQuery<TKey, TEntity>(repository);
        }

        /// <summary>Starts a LINQ search with a filter. See <see cref="SolrQuery{TKey, TEntity}.Where(System.Linq.Expressions.Expression{System.Func{TEntity, bool}}, string?)"/>.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <param name="predicate">The condition, like <c>item =&gt; item.Price &lt; 20</c>.</param>
        /// <param name="tag">A tag for the filter, so a facet can leave it out with its excludeTag.</param>
        /// <returns>A new query.</returns>
        /// <exception cref="NotSupportedException">Part of the condition can't be turned into a Solr query.</exception>
        public static SolrQuery<TKey, TEntity> Where<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, bool>> predicate, string? tag = null)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().Where(predicate, tag);
        }

        /// <summary>Starts a LINQ search with a SolrCore filter.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <param name="filter">The filter.</param>
        /// <param name="tag">A tag for the filter, so a facet can leave it out with its excludeTag.</param>
        /// <returns>A new query.</returns>
        public static SolrQuery<TKey, TEntity> Where<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository, Query filter, string? tag = null)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().Where(filter, tag);
        }

        /// <summary>Starts a LINQ search with a condition that counts toward the relevance score.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <param name="predicate">The condition, like <c>item =&gt; item.Price &lt; 20</c>.</param>
        /// <returns>A new query.</returns>
        /// <exception cref="NotSupportedException">Part of the condition can't be turned into a Solr query.</exception>
        public static SolrQuery<TKey, TEntity> Search<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, bool>> predicate)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().Search(predicate);
        }

        /// <summary>Starts a LINQ search with a SolrCore query that counts toward the relevance score.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <param name="query">The query.</param>
        /// <returns>A new query.</returns>
        public static SolrQuery<TKey, TEntity> Search<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository, Query query)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().Search(query);
        }

        /// <summary>Starts a LINQ search for the documents whose vector property is nearest to a vector.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <param name="field">The vector property.</param>
        /// <param name="vector">The vector to compare with.</param>
        /// <param name="topK">How many nearest documents to find.</param>
        /// <returns>A new query.</returns>
        public static SolrQuery<TKey, TEntity> SearchNearest<TKey, TEntity, TValue>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, TValue>> field, IReadOnlyList<float> vector, int topK = 10)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().SearchNearest(field, vector, topK);
        }

        /// <summary>Starts a LINQ search for the documents most like one document, by the words they share in text properties. The document itself isn't returned.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <param name="id">The id of the document to compare with. Solr returns an error, thrown as <see cref="SolrException"/>, when no document has it.</param>
        /// <param name="fields">The text properties to compare, like <c>item =&gt; item.Description</c>.</param>
        /// <returns>A new query.</returns>
        /// <exception cref="ArgumentException">There are no properties.</exception>
        public static SolrQuery<TKey, TEntity> SearchSimilar<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository, TKey id, params Expression<Func<TEntity, object?>>[] fields)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().SearchSimilar(id, fields);
        }

        /// <summary>Starts a LINQ search that returns a nested document property with each result. Without it, Solr leaves nested documents out.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <typeparam name="TChild">The nested document class.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <param name="children">
        /// The property that holds the nested documents, like <c>item =&gt; item.Parts</c>. To sort or page the children, add Where, OrderBy, ThenBy, Skip and Take,
        /// like <c>item =&gt; item.Parts.OrderBy(part =&gt; part.Price).Take(5)</c>.
        /// </param>
        /// <param name="filter">Which children to return. Leave it out to return them all.</param>
        /// <param name="limit">The most children to return for each result. Leave it out to return them all.</param>
        /// <returns>A new query.</returns>
        /// <exception cref="ArgumentException">The property holds values like strings or numbers, not nested documents.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> or Take isn't positive, or Skip is negative.</exception>
        /// <exception cref="NotSupportedException">Part of the filter or sort can't be turned into a Solr query, or Skip or Take comes before Where or a sort.</exception>
        public static SolrQuery<TKey, TEntity> IncludeChildren<TKey, TEntity, TChild>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, IEnumerable<TChild>?>> children, Expression<Func<TChild, bool>>? filter = null, int? limit = null)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().IncludeChildren(children, filter, limit);
        }

        /// <summary>Starts a LINQ search that returns something made from each document.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <typeparam name="TResult">What the selector makes.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <param name="selector">Makes the result from a document.</param>
        /// <returns>A new query.</returns>
        public static SolrSelectQuery<TKey, TEntity, TResult> Select<TKey, TEntity, TResult>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, TResult>> selector)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().Select(selector);
        }

        /// <summary>Starts a LINQ search sorted by a property, lowest first.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <returns>A new query.</returns>
        public static SolrQuery<TKey, TEntity> OrderBy<TKey, TEntity, TValue>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, TValue>> field)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().OrderBy(field);
        }

        /// <summary>Starts a LINQ search sorted by a property, highest first.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <returns>A new query.</returns>
        public static SolrQuery<TKey, TEntity> OrderByDescending<TKey, TEntity, TValue>(this ISolrRepository<TKey, TEntity> repository, Expression<Func<TEntity, TValue>> field)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().OrderByDescending(field);
        }

        /// <summary>Reads every document, a page at a time, with Solr's cursor paging.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The documents, read as they're needed.</returns>
        public static IAsyncEnumerable<TEntity> AsAsyncEnumerable<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository, CancellationToken cancellationToken = default)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().AsAsyncEnumerable(cancellationToken: cancellationToken);
        }

        /// <summary>Starts a LINQ search without the type's default queries, such as the soft delete check.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <param name="repository">The repository to search.</param>
        /// <returns>A new query.</returns>
        public static SolrQuery<TKey, TEntity> IgnoreDefaultQueries<TKey, TEntity>(this ISolrRepository<TKey, TEntity> repository)
            where TEntity : class where TKey : IEquatable<TKey>
        {
            return repository.Query().IgnoreDefaultQueries();
        }
    }
}
