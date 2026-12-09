namespace SolrCore.Repository
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Connection;
    using Interceptors;
    using Models;
    using Query;
    using QueryBuilder;
    using Serializer;

    /// <summary>
    /// The <see cref="ISolrRepository{TKey, TEntity}"/> that <see cref="SolrCoreBuilder.AddSolrRepository{TKey, TEntity}(string)"/> registers.
    /// </summary>
    /// <typeparam name="TKey">The type of the document id.</typeparam>
    /// <typeparam name="TEntity">The class a document is read into and written from.</typeparam>
    public class SolrRepository<TKey, TEntity> : ISolrRepository<TKey, TEntity> where TEntity : class where TKey : IEquatable<TKey>
    {
        private const string IdField = "id";
        private const int IdsPerQuery = 500;
        private const int IdsPerPage = 10_000;
        private readonly SolrRepositoryOptions _options;
        private readonly ISolrSerializer _serializer;
        private readonly ISolrConnection _solrConnection;
        private readonly ISolrWriteInterceptor _writeInterceptor;

        /// <summary>
        /// Creates a repository for one core. Use <see cref="SolrCoreBuilder.AddSolrRepository{TKey, TEntity}(string)"/> rather than calling this yourself.
        /// </summary>
        /// <param name="options">The core and its defaults.</param>
        /// <param name="solrConnection">Sends requests to the Solr server.</param>
        /// <param name="serializer">Turns documents into JSON and back.</param>
        /// <param name="writeInterceptor">Runs before every write.</param>
        /// <exception cref="ArgumentNullException"><paramref name="options"/> or its default commit is null.</exception>
        /// <exception cref="ArgumentException">The core name is empty.</exception>
        public SolrRepository(SolrRepositoryOptions options,
            ISolrConnection solrConnection,
            ISolrSerializer serializer,
            ISolrWriteInterceptor writeInterceptor)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentException.ThrowIfNullOrEmpty(options.CoreName);
            ArgumentNullException.ThrowIfNull(options.DefaultCommit);
            _options = options;
            _solrConnection = solrConnection;
            _serializer = serializer;
            _writeInterceptor = writeInterceptor;

            // Default queries like soft delete are registered in the entity's static constructor, which .NET only runs once the entity type itself is used.
            RuntimeHelpers.RunClassConstructor(typeof(TEntity).TypeHandle);
        }

        /// <inheritdoc />
        public async Task AddAsync(TEntity item, SolrCommit? commit = null, CancellationToken cancellationToken = default)
        {
            await AddRangeAsync(new[] { item }, commit, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task AddRangeAsync(IEnumerable<TEntity> items, SolrCommit? commit = null, CancellationToken cancellationToken = default)
        {
            var documents = items.ToArray();
            if (documents.Length == 0)
            {
                return;
            }

            Activate(documents);
            await _writeInterceptor.BeforeWriteAsync(documents, SolrWriteAction.Add, cancellationToken).ConfigureAwait(false);

            if (_options.UseOverwriteProtection && documents is IEnumerable<ISolrId<TKey>> solrIdDocuments)
            {
                await ConfirmIdsNotInUseAsync(solrIdDocuments.ToArray(), cancellationToken).ConfigureAwait(false);
            }

            await PostAsync(_serializer.Serialize(documents), commit, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<SolrResponse<TEntity>> GetAsync(QueryBuilder query, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default)
        {
            return await GetAsync<TEntity>(query, ignoreDefaultQueries, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<SolrResponse<TResult>> GetAsync<TResult>(QueryBuilder query, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default) where TResult : class
        {
            return await QueryAsync<TResult>(query, CreateBuilder(ignoreDefaultQueries), cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<SolrResponse<TEntity>> GetByIdAsync(string id, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default)
        {
            var query = GetByIdQuery<TEntity>(id);
            return await GetAsync<TEntity>(query, ignoreDefaultQueries, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<SolrResponse<TResult>> GetByIdAsync<TResult>(string id, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default) where TResult : class
        {
            var query = GetByIdQuery<TResult>(id);
            return await QueryAsync<TResult>(query, CreateBuilder(ignoreDefaultQueries), cancellationToken).ConfigureAwait(false);
        }

        private static QueryBuilder GetByIdQuery<TResult>(string id) where TResult : class
        {
            return new QueryBuilder(new Q(new ByField(IdField, id)));
        }

        /// <inheritdoc />
        public async Task UpdateAsync(TEntity item, SolrCommit? commit = null, CancellationToken cancellationToken = default)
        {
            await UpdateRangeAsync<TEntity>(new[] { item }, commit, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task UpdateAsync<TUpdate>(TUpdate item, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TUpdate : class
        {
            await UpdateRangeAsync<TUpdate>(new[] { item }, commit, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task UpdateRangeAsync(IEnumerable<TEntity> items, SolrCommit? commit = null, CancellationToken cancellationToken = default)
        {
            await UpdateRangeAsync<TEntity>(items, commit, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task UpdateRangeAsync<TUpdate>(IEnumerable<TUpdate> items, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TUpdate : class
        {
            await WriteAsync(items.ToArray(), SolrWriteAction.Update, commit, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task DeleteAsync<TDelete>(TKey id, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new()
        {
            if (IsDeletedByUpdate<TDelete>())
            {
                await DeleteByUpdateAsync<TDelete>(new[] { id }, commit, cancellationToken).ConfigureAwait(false);
                return;
            }

            await PostAsync(_serializer.Serialize(new Delete { Value = new[] { id } }), commit, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task DeleteAsync<TDelete>(Query query, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new()
        {
            if (IsDeletedByUpdate<TDelete>())
            {
                var ids = await GetIdsAsync(query, cancellationToken).ConfigureAwait(false);
                await DeleteByUpdateAsync<TDelete>(ids, commit, cancellationToken).ConfigureAwait(false);
                return;
            }

            var deleteQuery = NestedDocuments<TDelete>.CanExist ? new DeleteWithChildrenQuery(query) : query;
            await PostDeleteQueryAsync(deleteQuery.Render(CreateBuilder()), commit, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task DeleteAllAsync<TDelete>(SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new()
        {
            if (IsDeletedByUpdate<TDelete>())
            {
                var parentDocuments = new ParentWhich(minusNestPath: new MinusNestPath(new NestPath()));
                var ids = await GetIdsAsync(parentDocuments, cancellationToken).ConfigureAwait(false);
                await DeleteByUpdateAsync<TDelete>(ids, commit, cancellationToken).ConfigureAwait(false);
                return;
            }

            await PostDeleteQueryAsync(new AllQuery().Render(CreateBuilder()), commit, cancellationToken).ConfigureAwait(false);
        }

        private Builder CreateBuilder(bool ignoreDefaultQueries = false)
        {
            var defaultRows = _options.DefaultRows ?? SolrServerOptions.SolrDefaultRows;
            return new Builder(SolrEntity<TEntity>.Translations, SolrEntity<TEntity>.DefaultQueries, ignoreDefaultQueries, defaultRows);
        }

        private static void Activate(IEnumerable<TEntity> documents)
        {
            foreach (var softDeleteDocument in documents.OfType<ISolrSoftDelete>())
            {
                softDeleteDocument.Active = true;
            }
        }

        private static bool IsDeletedByUpdate<TDelete>()
        {
            return typeof(ISolrDeleteAsUpdate).IsAssignableFrom(typeof(TDelete)) || typeof(ISolrSoftDelete).IsAssignableFrom(typeof(TDelete));
        }

        private async Task DeleteByUpdateAsync<TDelete>(IReadOnlyCollection<TKey> ids, SolrCommit? commit, CancellationToken cancellationToken) where TDelete : class, ISolrDocument<TKey>, new()
        {
            var batches = ids.Chunk(IdsPerPage).ToArray();
            for (var i = 0; i < batches.Length; i++)
            {
                var isLastBatch = i == batches.Length - 1;
                await DeleteBatchByUpdateAsync<TDelete>(batches[i], isLastBatch ? commit : SolrCommit.None, cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task DeleteBatchByUpdateAsync<TDelete>(IReadOnlyCollection<TKey> ids, SolrCommit? commit, CancellationToken cancellationToken) where TDelete : class, ISolrDocument<TKey>, new()
        {
            if (typeof(ISolrDeleteAsUpdate).IsAssignableFrom(typeof(TDelete)))
            {
                var updates = ids.Select(id => new TDelete { Id = id }).ToArray();
                await WriteAsync(updates, SolrWriteAction.Delete, commit, cancellationToken).ConfigureAwait(false);
                return;
            }

            var activeFieldName = SolrEntity<TDelete>.GetFieldName(nameof(ISolrSoftDelete.Active));
            var softDeletes = ids.Select(id => new Dictionary<string, object>
            {
                [IdField] = id,
                [activeFieldName] = new Set(false)
            }).ToArray();

            await WriteAsync(softDeletes, SolrWriteAction.Delete, commit, cancellationToken).ConfigureAwait(false);
        }

        private async Task WriteAsync<TDocument>(IReadOnlyCollection<TDocument> documents, SolrWriteAction action, SolrCommit? commit, CancellationToken cancellationToken) where TDocument : class
        {
            if (documents.Count == 0)
            {
                return;
            }

            await _writeInterceptor.BeforeWriteAsync(documents, action, cancellationToken).ConfigureAwait(false);
            await PostAsync(_serializer.Serialize(documents), commit, cancellationToken).ConfigureAwait(false);
        }

        private async Task PostDeleteQueryAsync(string query, SolrCommit? commit, CancellationToken cancellationToken)
        {
            var deleteQuery = new Delete
            {
                Value = new DeleteQuery
                {
                    Query = query
                }
            };

            await PostAsync(_serializer.Serialize(deleteQuery), commit, cancellationToken).ConfigureAwait(false);
        }

        private async Task PostAsync(string body, SolrCommit? commit, CancellationToken cancellationToken)
        {
            await _solrConnection.PostAsync(body, _options.CoreName, commit ?? _options.DefaultCommit, cancellationToken).ConfigureAwait(false);
        }

        private async Task<SolrResponse<TResult>> QueryAsync<TResult>(QueryBuilder query, Builder builder, CancellationToken cancellationToken) where TResult : class
        {
            var parameters = query.BuildParameters(builder);
            var responseContent = await _solrConnection.QueryAsync(parameters, _options.CoreName, cancellationToken).ConfigureAwait(false);
            return _serializer.Deserialize<SolrResponse<TResult>>(responseContent) ?? new SolrResponse<TResult>();
        }

        private async Task<IReadOnlyCollection<TKey>> GetIdsAsync(Query query, CancellationToken cancellationToken)
        {
            var ids = new List<TKey>();
            var cursorMark = CursorMark.Start;
            while (true)
            {
                var page = new QueryBuilder(
                    new Q(query),
                    new FL(new Fields(IdField)),
                    new Rows(IdsPerPage),
                    new Sort(IdField),
                    new CursorMark(cursorMark));

                var response = await QueryAsync<IdResponse<TKey>>(page, CreateBuilder(), cancellationToken).ConfigureAwait(false);
                ids.AddRange(response.Response.Docs.Select(document => document.Id));

                var nextCursorMark = response.NextCursorMark;
                if (nextCursorMark == null || nextCursorMark == cursorMark)
                {
                    return ids;
                }

                cursorMark = nextCursorMark;
            }
        }

        private async Task ConfirmIdsNotInUseAsync(IReadOnlyCollection<ISolrId<TKey>> documents, CancellationToken cancellationToken)
        {
            var documentsToRenew = documents;
            while (documentsToRenew.Count > 0)
            {
                foreach (var document in documentsToRenew)
                {
                    document.NewId();
                }

                var idsInUse = await GetIdsInUseAsync(documentsToRenew, cancellationToken).ConfigureAwait(false);
                documentsToRenew = documentsToRenew.Where(document => idsInUse.Contains(document.Id)).ToArray();
            }
        }

        private async Task<ISet<TKey>> GetIdsInUseAsync(IEnumerable<ISolrId<TKey>> documents, CancellationToken cancellationToken)
        {
            var idsInUse = new HashSet<TKey>();
            foreach (var batch in documents.Chunk(IdsPerQuery))
            {
                var idQueries = batch.Select(document => (IQuery)new ByField(IdField, document.Id)).ToArray();
                var query = new QueryBuilder(
                    new Q(new SameOperatorQuery(idQueries)),
                    new QOperator(),
                    new FL(new Fields(IdField)),
                    new Rows(batch.Length));

                var response = await QueryAsync<IdResponse<TKey>>(query, new Builder(), cancellationToken).ConfigureAwait(false);
                idsInUse.UnionWith(response.Response.Docs.Select(document => document.Id));
            }

            return idsInUse;
        }
    }
}
