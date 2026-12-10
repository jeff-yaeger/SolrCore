namespace SolrCore.Repository
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Runtime.CompilerServices;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Autocompletion;
    using Connection;
    using Interceptors;
    using Linq;
    using Models;
    using Query;
    using QueryBuilder;
    using Serializer;

    /// <summary>
    /// The <see cref="ISolrRepository{TKey, TEntity}"/> that <see cref="SolrCoreBuilder.AddSolrRepository{TKey, TEntity}(string)"/> registers.
    /// </summary>
    /// <typeparam name="TKey">The type of the document id.</typeparam>
    /// <typeparam name="TEntity">The class a document is read into and written from.</typeparam>
    public class SolrRepository<TKey, [DynamicallyAccessedMembers(DocumentMembers.Entity)] TEntity> : ISolrRepository<TKey, TEntity> where TEntity : class where TKey : IEquatable<TKey>
    {
        private const string DocumentsField = "docs";
        private const string IdField = "id";
        private const int IdsPerQuery = 500;
        private const int IdsPerPage = 10_000;
        private const string NextCursorMarkField = "nextCursorMark";
        private const string ResponseField = "response";
        private const string SuggestHandler = "suggest";
        private const string SuggesterNotBuilt = "suggester was not built";

        // Solr returns a suggestion for each document, so documents with the same text take up several places in its count.
        // Asking for more leaves room to drop those repeats and still return as many suggestions as asked for.
        private const int SuggestionsAskedPerSuggestion = 5;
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
        [UnconditionalSuppressMessage("Trimming", "IL2059", Justification = "TEntity keeps its non-public constructors through DynamicallyAccessedMembers, and those include the static constructor. The analyzer doesn't connect that annotation to RunClassConstructor.")]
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
            ScoredDocumentConverterFactory.Prepare<TEntity>();
        }

        internal SavedEnumValues SavedEnumValues
        {
            get
            {
                return _serializer is SolrSerializer solrSerializer ? solrSerializer.SavedEnumValues : SavedEnumValues.WithReflection;
            }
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

        /// <inheritdoc />
        public async Task<List<Suggestion>> SuggestAsync(string text, int count = 10, string? dictionary = null, string? contextFilter = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
            if (!HasWords(text))
            {
                return new List<Suggestion>();
            }

            var parameters = CreateSuggestParameters(text, dictionary);
            var askedCount = count > int.MaxValue / SuggestionsAskedPerSuggestion ? int.MaxValue : count * SuggestionsAskedPerSuggestion;
            parameters.Add(new KeyValuePair<string, string>("suggest.count", askedCount.ToString(CultureInfo.InvariantCulture)));
            if (!string.IsNullOrWhiteSpace(contextFilter))
            {
                parameters.Add(new KeyValuePair<string, string>("suggest.cfq", contextFilter));
            }

            var responseContent = await QuerySuggesterAsync(parameters, cancellationToken).ConfigureAwait(false);
            return SuggestionReader.Read(responseContent).Take(count).ToList();
        }

        /// <inheritdoc />
        public async Task BuildSuggesterAsync(string? dictionary = null, CancellationToken cancellationToken = default)
        {
            // On SolrCloud, Solr reports a build without any text as failed even though every shard built, because the shards send back no suggestions to merge.
            var parameters = CreateSuggestParameters("build", dictionary);
            parameters.Add(new KeyValuePair<string, string>("suggest.build", "true"));
            await QuerySuggesterAsync(parameters, cancellationToken).ConfigureAwait(false);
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
        public async Task DeleteAsync<[DynamicallyAccessedMembers(DocumentMembers.Document)] TDelete>(TKey id, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new()
        {
            if (IsDeletedByUpdate<TDelete>())
            {
                await DeleteByUpdateAsync<TDelete>(new[] { id }, commit, cancellationToken).ConfigureAwait(false);
                return;
            }

            await PostAsync(_serializer.Serialize(new Delete { Value = new object[] { id } }), commit, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task DeleteAsync<[DynamicallyAccessedMembers(DocumentMembers.Document)] TDelete>(Query query, SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new()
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
        public async Task DeleteAllAsync<[DynamicallyAccessedMembers(DocumentMembers.Document)] TDelete>(SolrCommit? commit = null, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new()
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

        private async Task DeleteByUpdateAsync<[DynamicallyAccessedMembers(DocumentMembers.Document)] TDelete>(IReadOnlyCollection<TKey> ids, SolrCommit? commit, CancellationToken cancellationToken) where TDelete : class, ISolrDocument<TKey>, new()
        {
            var batches = ids.Chunk(IdsPerPage).ToArray();
            for (var i = 0; i < batches.Length; i++)
            {
                var isLastBatch = i == batches.Length - 1;
                await DeleteBatchByUpdateAsync<TDelete>(batches[i], isLastBatch ? commit : SolrCommit.None, cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task DeleteBatchByUpdateAsync<[DynamicallyAccessedMembers(DocumentMembers.Document)] TDelete>(IReadOnlyCollection<TKey> ids, SolrCommit? commit, CancellationToken cancellationToken) where TDelete : class, ISolrDocument<TKey>, new()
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

        // Solr's analyzers drop punctuation and most symbols, but keep emoji. With no word left, the suggester returns its top suggestions for any text.
        private static bool HasWords(string text)
        {
            return text.EnumerateRunes().Any(character => Rune.IsLetterOrDigit(character) || Rune.GetUnicodeCategory(character) == UnicodeCategory.OtherSymbol);
        }

        private static List<KeyValuePair<string, string>> CreateSuggestParameters(string text, string? dictionary)
        {
            // The handler may leave suggest off in its defaults, and then Solr ignores the rest.
            var parameters = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("suggest", "true"),
                new KeyValuePair<string, string>("suggest.q", text)
            };
            if (dictionary != null)
            {
                parameters.Add(new KeyValuePair<string, string>("suggest.dictionary", dictionary));
            }

            return parameters;
        }

        private async Task<string> QuerySuggesterAsync(IReadOnlyList<KeyValuePair<string, string>> parameters, CancellationToken cancellationToken)
        {
            try
            {
                return await _solrConnection.QueryAsync(parameters, _options.CoreName, SuggestHandler, cancellationToken).ConfigureAwait(false);
            }
            catch (SolrException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
            {
                throw new SolrException(exception.StatusCode, exception.RequestPath, $"{exception.SolrMessage.TrimEnd('.')}. If the core exists, it has no /suggest handler. The Autocomplete section of SolrCore's README shows how to add one.");
            }
            catch (SolrException exception) when (exception.SolrMessage.Contains(SuggesterNotBuilt, StringComparison.OrdinalIgnoreCase))
            {
                throw new SolrException(exception.StatusCode, exception.RequestPath, $"{exception.SolrMessage.TrimEnd('.')}. Build it with BuildSuggesterAsync after adding documents, or set buildOnStartup or buildOnCommit in its config.");
            }
        }

        // Ids are read straight from the JSON, so a JSON context for Native AOT doesn't have to list a response type for them.
        private async Task<(List<TKey> Ids, string? NextCursorMark)> QueryIdsAsync(QueryBuilder query, Builder builder, CancellationToken cancellationToken)
        {
            var parameters = query.BuildParameters(builder);
            var responseContent = await _solrConnection.QueryAsync(parameters, _options.CoreName, cancellationToken).ConfigureAwait(false);
            using var response = JsonDocument.Parse(responseContent);
            var ids = new List<TKey>();
            if (response.RootElement.TryGetProperty(ResponseField, out var result) && result.TryGetProperty(DocumentsField, out var documents))
            {
                foreach (var document in documents.EnumerateArray())
                {
                    if (document.TryGetProperty(IdField, out var id))
                    {
                        ids.Add(_serializer.Deserialize<TKey>(id.GetRawText())!);
                    }
                }
            }

            var nextCursorMark = response.RootElement.TryGetProperty(NextCursorMarkField, out var cursorMark) ? cursorMark.GetString() : null;
            return (ids, nextCursorMark);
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

                var (pageIds, nextCursorMark) = await QueryIdsAsync(page, CreateBuilder(), cancellationToken).ConfigureAwait(false);
                ids.AddRange(pageIds);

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

                var (ids, _) = await QueryIdsAsync(query, new Builder(), cancellationToken).ConfigureAwait(false);
                idsInUse.UnionWith(ids);
            }

            return idsInUse;
        }
    }
}
