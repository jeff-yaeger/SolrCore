namespace SolrCore.Repository
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Connection;
    using Interceptors;
    using Models;
    using Query;
    using QueryBuilder;
    using Serializer;

    public class SolrRepository<TKey, TEntity> : ISolrRepository<TKey, TEntity> where TEntity : class where TKey : IEquatable<TKey>
    {
        private const string IdField = "id";
        private static string _coreName = string.Empty;
        private static bool _useOverwriteProtection;
        private readonly ISolrSerializer _serializer;
        private readonly ISolrConnection _solrConnection;
        private readonly ISolrWriteInterceptor _writeInterceptor;

        public SolrRepository(ISolrConnection solrConnection,
            ISolrSerializer serializer,
            ISolrWriteInterceptor writeInterceptor)
        {
            _solrConnection = solrConnection;
            _serializer = serializer;
            _writeInterceptor = writeInterceptor;
        }

        public async Task<bool> AddAsync(TEntity item, bool commit = true, CancellationToken cancellationToken = default)
        {
            return await AddRangeAsync(new[] { item }, commit, cancellationToken).ConfigureAwait(false);
        }

        public async Task<bool> AddRangeAsync(IEnumerable<TEntity> items, bool commit = true, CancellationToken cancellationToken = default)
        {
            var documents = items.ToArray();
            Activate(documents);
            await _writeInterceptor.BeforeWriteAsync(documents, SolrWriteAction.Add, cancellationToken).ConfigureAwait(false);

            if (_useOverwriteProtection && documents is IEnumerable<ISolrId<TKey>> solrIdDocuments)
            {
                await ConfirmIdsNotInUseAsync(solrIdDocuments.ToArray(), cancellationToken).ConfigureAwait(false);
            }

            return await PostDocumentsAsync(documents, commit, cancellationToken).ConfigureAwait(false);
        }

        public async Task<SolrResponse<TEntity>> GetAsync(IQuery query, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default)
        {
            return await GetAsync<TEntity>(query, CreateBuilder(ignoreDefaultQueries), cancellationToken).ConfigureAwait(false);
        }

        public async Task<SolrResponse<TResult>> GetAsync<TResult>(IQuery query, bool ignoreDefaultQueries = false, CancellationToken cancellationToken = default) where TResult : class
        {
            var builder = typeof(SolrEntity<>).IsAssignableFrom(typeof(TResult))
                ? CreateBuilder(ignoreDefaultQueries)
                : new Builder(ignoreDefaultQueries: ignoreDefaultQueries);

            return await GetAsync<TResult>(query, builder, cancellationToken).ConfigureAwait(false);
        }

        public async Task<bool> UpdateAsync(TEntity item, bool commit = true, CancellationToken cancellationToken = default)
        {
            return await UpdateRangeAsync<TEntity>(new[] { item }, commit, cancellationToken).ConfigureAwait(false);
        }

        public async Task<bool> UpdateAsync<TUpdate>(TUpdate item, bool commit = true, CancellationToken cancellationToken = default) where TUpdate : class
        {
            return await UpdateRangeAsync<TUpdate>(new[] { item }, commit, cancellationToken).ConfigureAwait(false);
        }

        public async Task<bool> UpdateRangeAsync(IEnumerable<TEntity> items, bool commit = true, CancellationToken cancellationToken = default)
        {
            return await UpdateRangeAsync<TEntity>(items, commit, cancellationToken).ConfigureAwait(false);
        }

        public async Task<bool> UpdateRangeAsync<TUpdate>(IEnumerable<TUpdate> items, bool commit = true, CancellationToken cancellationToken = default) where TUpdate : class
        {
            return await WriteAsync(items.ToArray(), SolrWriteAction.Update, commit, cancellationToken).ConfigureAwait(false);
        }

        public async Task<bool> DeleteAsync<TDelete>(TKey id, bool commit = true, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new()
        {
            if (IsDeletedByUpdate<TDelete>())
            {
                return await DeleteByUpdateAsync<TDelete>(new[] { id }, commit, cancellationToken).ConfigureAwait(false);
            }

            var byId = new ByField(IdField, id);
            byId.AddQuotes();
            return await PostDeleteQueryAsync(byId.Render(CreateBuilder()), commit, cancellationToken).ConfigureAwait(false);
        }

        public async Task<bool> DeleteAsync<TDelete>(Query query, bool commit = true, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new()
        {
            if (IsDeletedByUpdate<TDelete>())
            {
                var ids = await GetIdsAsync(query, cancellationToken).ConfigureAwait(false);
                return await DeleteByUpdateAsync<TDelete>(ids, commit, cancellationToken).ConfigureAwait(false);
            }

            return await PostDeleteQueryAsync(query.Render(CreateBuilder()), commit, cancellationToken).ConfigureAwait(false);
        }

        public async Task<bool> DeleteAllAsync<TDelete>(bool commit = true, CancellationToken cancellationToken = default) where TDelete : class, ISolrDocument<TKey>, new()
        {
            if (IsDeletedByUpdate<TDelete>())
            {
                var parentDocuments = new ParentWhich(minusNestPath: new MinusNestPath(new Path()));
                var ids = await GetIdsAsync(parentDocuments, cancellationToken).ConfigureAwait(false);
                return await DeleteByUpdateAsync<TDelete>(ids, commit, cancellationToken).ConfigureAwait(false);
            }

            return await PostDeleteQueryAsync(new AllQuery().Render(CreateBuilder()), commit, cancellationToken).ConfigureAwait(false);
        }

        public static void SetCoreName(string coreName)
        {
            _coreName = coreName;
        }

        public static void SetOverwriteProtection(bool useOverwriteProtection)
        {
            _useOverwriteProtection = useOverwriteProtection;
        }

        private static Builder CreateBuilder(bool ignoreDefaultQueries = false)
        {
            return new Builder(SolrEntity<TEntity>.Translations, SolrEntity<TEntity>.DefaultQueries, ignoreDefaultQueries);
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

        private async Task<bool> DeleteByUpdateAsync<TDelete>(IReadOnlyCollection<TKey> ids, bool commit, CancellationToken cancellationToken) where TDelete : class, ISolrDocument<TKey>, new()
        {
            if (typeof(ISolrDeleteAsUpdate).IsAssignableFrom(typeof(TDelete)))
            {
                var updates = ids.Select(id => new TDelete { Id = id }).ToArray();
                return await WriteAsync(updates, SolrWriteAction.Delete, commit, cancellationToken).ConfigureAwait(false);
            }

            var activeFieldName = SolrEntity<TDelete>.GetFieldName(nameof(ISolrSoftDelete.Active));
            var softDeletes = ids.Select(id => new Dictionary<string, object>
            {
                [IdField] = id,
                [activeFieldName] = new Set(false)
            }).ToArray();

            return await WriteAsync(softDeletes, SolrWriteAction.Delete, commit, cancellationToken).ConfigureAwait(false);
        }

        private async Task<bool> WriteAsync<TDocument>(IReadOnlyCollection<TDocument> documents, SolrWriteAction action, bool commit, CancellationToken cancellationToken) where TDocument : class
        {
            await _writeInterceptor.BeforeWriteAsync(documents, action, cancellationToken).ConfigureAwait(false);
            return await PostDocumentsAsync(documents, commit, cancellationToken).ConfigureAwait(false);
        }

        private async Task<bool> PostDocumentsAsync<TDocument>(IReadOnlyCollection<TDocument> documents, bool commit, CancellationToken cancellationToken)
        {
            return await _solrConnection.PostAsync(_serializer.Serialize(documents), _coreName, commit, cancellationToken).ConfigureAwait(false);
        }

        private async Task<bool> PostDeleteQueryAsync(string query, bool commit, CancellationToken cancellationToken)
        {
            var deleteQuery = _serializer.Serialize(new Delete
            {
                Value = new DeleteQuery
                {
                    Query = query
                }
            });

            return await _solrConnection.PostAsync(deleteQuery, _coreName, commit, cancellationToken).ConfigureAwait(false);
        }

        private async Task<SolrResponse<TResult>> GetAsync<TResult>(IQuery query, Builder builder, CancellationToken cancellationToken) where TResult : class
        {
            var rendered = query.Render(builder);
            var responseContent = await _solrConnection.GetAsync(rendered, _coreName, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrEmpty(responseContent))
            {
                return new SolrResponse<TResult>();
            }

            return _serializer.Deserialize<SolrResponse<TResult>>(responseContent) ?? new SolrResponse<TResult>();
        }

        private async Task<IReadOnlyCollection<TKey>> GetIdsAsync(Query query, CancellationToken cancellationToken)
        {
            var queryBuilder = new QueryBuilder(
                new Q(query),
                new FL(new Fields(IdField)));

            var response = await GetAsync<IdResponse<TKey>>(queryBuilder, CreateBuilder(), cancellationToken).ConfigureAwait(false);
            return response.Response.Docs.Select(document => document.Id).ToArray();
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
            var idQueries = documents.Select(document => (IQuery)new ByField(IdField, document.Id)).ToArray();
            var query = new QueryBuilder(
                new Q(new SameOperatorQuery(idQueries)),
                new QOperator(),
                new FL(new Fields(IdField)));

            var response = await GetAsync<IdResponse<TKey>>(query, new Builder(), cancellationToken).ConfigureAwait(false);
            return new HashSet<TKey>(response.Response.Docs.Select(document => document.Id));
        }
    }
}
