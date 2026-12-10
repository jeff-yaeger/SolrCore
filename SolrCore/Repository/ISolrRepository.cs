namespace SolrCore.Repository
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Threading;
    using System.Threading.Tasks;
    using Autocompletion;
    using Models;
    using QueryBuilder;

    /// <summary>
    /// Reads and writes one Solr core as <typeparamref name="TEntity"/> documents. Register it with
    /// <see cref="SolrCoreBuilder.AddSolrRepository{TKey, TEntity}(string)"/> and inject it, or start LINQ queries from it with <c>Query()</c> and <c>Where</c>.
    /// </summary>
    /// <typeparam name="TKey">The type of the document id.</typeparam>
    /// <typeparam name="TEntity">The class a document is read into and written from.</typeparam>
    public interface ISolrRepository<TKey, TEntity> where TEntity : class where TKey : IEquatable<TKey>
    {
        /// <summary>
        /// Adds a document, replacing any document with the same id. A soft-delete document is made active.
        /// </summary>
        /// <param name="item">The document to add.</param>
        /// <param name="commit">When Solr makes the change searchable. Leave it null to use the repository's <see cref="SolrRepositoryOptions.DefaultCommit"/>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task AddAsync(TEntity item, SolrCommit? commit = null, CancellationToken cancellationToken = default);
        /// <summary>
        /// Adds documents in one request, replacing any documents with the same ids. Soft-delete documents are made active.
        /// With overwrite protection on, documents that implement <see cref="ISolrId{TKey}"/> get new ids that aren't in use yet.
        /// </summary>
        /// <param name="items">The documents to add. Nothing is sent when there are none.</param>
        /// <param name="commit">When Solr makes the change searchable. Leave it null to use the repository's <see cref="SolrRepositoryOptions.DefaultCommit"/>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task AddRangeAsync(IEnumerable<TEntity> items, SolrCommit? commit = null, CancellationToken cancellationToken = default);
        /// <summary>
        /// Runs a search built with <see cref="QueryBuilder"/>, adding the type's default queries, such as the soft delete check, as filters.
        /// </summary>
        /// <param name="query">The search to run.</param>
        /// <param name="ignoreDefaultQueries">True to skip the type's default queries, such as the soft delete check, and find inactive documents too.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The matching documents, with any facets, highlighting and groups that were asked for.</returns>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task<SolrResponse<TEntity>> GetAsync(QueryBuilder query, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default);
        /// <summary>
        /// Runs a search built with <see cref="QueryBuilder"/> and reads the documents into <typeparamref name="TResult"/>,
        /// for example a smaller class to go with a field list. The default queries of <typeparamref name="TEntity"/> still apply.
        /// </summary>
        /// <typeparam name="TResult">The class each document is read into.</typeparam>
        /// <param name="query">The search to run.</param>
        /// <param name="ignoreDefaultQueries">True to skip the type's default queries, such as the soft delete check, and find inactive documents too.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The matching documents, with any facets, highlighting and groups that were asked for.</returns>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task<SolrResponse<TResult>> GetAsync<TResult>(QueryBuilder query, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default) where TResult : class;
        /// <summary>
        /// Replaces a whole document. Fields left null are removed from it.
        /// </summary>
        /// <param name="item">The document to write.</param>
        /// <param name="commit">When Solr makes the change searchable. Leave it null to use the repository's <see cref="SolrRepositoryOptions.DefaultCommit"/>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task UpdateAsync(TEntity item, SolrCommit? commit = null, CancellationToken cancellationToken = default);
        /// <summary>
        /// Changes some fields of a document with an atomic update. Give <typeparamref name="TUpdate"/> the id and a property per field to change,
        /// set to <see cref="Set"/>, <see cref="Increment"/>, <see cref="Add"/>, <see cref="AddDistinct"/> or <see cref="Remove"/>. Fields left null aren't changed.
        /// </summary>
        /// <typeparam name="TUpdate">The class holding the id and the changes.</typeparam>
        /// <param name="item">The changes to make.</param>
        /// <param name="commit">When Solr makes the change searchable. Leave it null to use the repository's <see cref="SolrRepositoryOptions.DefaultCommit"/>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task UpdateAsync<TUpdate>(TUpdate item, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TUpdate : class;
        /// <summary>
        /// Replaces whole documents in one request. Fields left null are removed from them.
        /// </summary>
        /// <param name="items">The documents to write. Nothing is sent when there are none.</param>
        /// <param name="commit">When Solr makes the change searchable. Leave it null to use the repository's <see cref="SolrRepositoryOptions.DefaultCommit"/>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task UpdateRangeAsync(IEnumerable<TEntity> items, SolrCommit? commit = null, CancellationToken cancellationToken = default);
        /// <summary>
        /// Changes some fields of several documents in one request. See <see cref="UpdateAsync{TUpdate}(TUpdate, SolrCommit?, CancellationToken)"/>.
        /// </summary>
        /// <typeparam name="TUpdate">The class holding the id and the changes.</typeparam>
        /// <param name="items">The changes to make. Nothing is sent when there are none.</param>
        /// <param name="commit">When Solr makes the change searchable. Leave it null to use the repository's <see cref="SolrRepositoryOptions.DefaultCommit"/>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task UpdateRangeAsync<TUpdate>(IEnumerable<TUpdate> items, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TUpdate : class;
        /// <summary>
        /// Deletes the document with this id. Types that implement <see cref="ISolrSoftDelete"/> are marked inactive, and types that implement
        /// <see cref="ISolrDeleteAsUpdate"/> are sent as an update instead. Other types are removed from Solr along with their nested documents.
        /// </summary>
        /// <typeparam name="TDelete">The document type, which decides how the delete is done.</typeparam>
        /// <param name="id">The id of the document.</param>
        /// <param name="commit">When Solr makes the change searchable. Leave it null to use the repository's <see cref="SolrRepositoryOptions.DefaultCommit"/>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task DeleteAsync<[DynamicallyAccessedMembers(DocumentMembers.Document)] TDelete>(TKey id, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new();
        /// <summary>
        /// Deletes every document that matches the query, the same way as <see cref="DeleteAsync{TDelete}(TKey, SolrCommit?, CancellationToken)"/>.
        /// Removing a parent also removes its nested documents.
        /// </summary>
        /// <typeparam name="TDelete">The document type, which decides how the delete is done.</typeparam>
        /// <param name="query">The documents to delete.</param>
        /// <param name="commit">When Solr makes the change searchable. Leave it null to use the repository's <see cref="SolrRepositoryOptions.DefaultCommit"/>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task DeleteAsync<[DynamicallyAccessedMembers(DocumentMembers.Document)] TDelete>(Query query, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new();
        /// <summary>
        /// Deletes every document in the core, the same way as <see cref="DeleteAsync{TDelete}(TKey, SolrCommit?, CancellationToken)"/>.
        /// </summary>
        /// <typeparam name="TDelete">The document type, which decides how the delete is done.</typeparam>
        /// <param name="commit">When Solr makes the change searchable. Leave it null to use the repository's <see cref="SolrRepositoryOptions.DefaultCommit"/>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task DeleteAllAsync<[DynamicallyAccessedMembers(DocumentMembers.Document)] TDelete>(SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new();
        /// <summary>
        /// Searches for the document with this id. A document added since the last commit isn't found until it's committed.
        /// </summary>
        /// <param name="id">The id of the document.</param>
        /// <param name="ignoreDefaultQueries">True to skip the type's default queries, such as the soft delete check, and find inactive documents too.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>A response holding the document, or no documents when none has this id.</returns>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task<SolrResponse<TEntity>> GetByIdAsync(string id, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default);
        /// <summary>
        /// Searches for the document with this id and reads it into <typeparamref name="TResult"/>. A document added since the last commit isn't found until it's committed.
        /// </summary>
        /// <typeparam name="TResult">The class the document is read into.</typeparam>
        /// <param name="id">The id of the document.</param>
        /// <param name="ignoreDefaultQueries">True to skip the type's default queries, such as the soft delete check, and find inactive documents too.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>A response holding the document, or no documents when none has this id.</returns>
        /// <exception cref="SolrException">Solr rejected the request.</exception>
        Task<SolrResponse<TResult>> GetByIdAsync<TResult>(string id, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default) where TResult : class;

        /// <summary>
        /// Asks Solr's suggester what the user may be typing, like "Mountain Bike" for "bik". It needs a /suggest handler in Solr's config and a built suggester, as the README shows.
        /// The suggester reads every document in the core, so the type's default queries don't apply: it can suggest soft-deleted documents unless a context filter leaves them out.
        /// To complete from the matches of a search instead, use <c>AutocompleteAsync</c>.
        /// </summary>
        /// <param name="text">
        /// What the user typed so far. Text without a letter, digit or emoji returns nothing without asking Solr, which would return its top suggestions for it.
        /// </param>
        /// <param name="count">The most suggestions to return. Suggestions with the same text and payload are returned once.</param>
        /// <param name="dictionary">The name of the suggester to ask, when the config has more than one. Leave it out to ask the handler's default.</param>
        /// <param name="contextFilter">A query on the suggester's context field, like <c>true</c>, to only suggest documents with that context. Empty means no filter.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The suggestions, highest weight first.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> isn't positive.</exception>
        /// <exception cref="SolrException">Solr rejected the request, for example because the core has no /suggest handler or the suggester isn't built.</exception>
        /// <exception cref="NotSupportedException">The repository doesn't implement this method.</exception>
        Task<List<Suggestion>> SuggestAsync(string text, int count = 10, string? dictionary = null, string? contextFilter = null, CancellationToken cancellationToken = default)
        {
            // It came in 11.6.0 with a body, so repositories written for earlier versions still build.
            throw new NotSupportedException($"{GetType().Name} doesn't ask Solr's suggester. Implement SuggestAsync to use it.");
        }

        /// <summary>
        /// Builds Solr's suggester from the documents in the core, on every shard. Call it after adding or deleting documents, unless the suggester's config builds it on each commit.
        /// It reads the whole core, so on a large core it can take a while.
        /// </summary>
        /// <param name="dictionary">The name of the suggester to build. Leave it out to build the handler's default.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>A task that completes when Solr has built it.</returns>
        /// <exception cref="SolrException">Solr rejected the request, for example because the core has no /suggest handler.</exception>
        /// <exception cref="NotSupportedException">The repository doesn't implement this method.</exception>
        Task BuildSuggesterAsync(string? dictionary = null, CancellationToken cancellationToken = default)
        {
            // It came in 11.6.0 with a body, so repositories written for earlier versions still build.
            throw new NotSupportedException($"{GetType().Name} doesn't build Solr's suggester. Implement BuildSuggesterAsync to use it.");
        }
    }
}
