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

        public SolrSelectQuery<TKey, TEntity, TResult> Skip(int count)
        {
            return new SolrSelectQuery<TKey, TEntity, TResult>(_query.Skip(count), _selector, _fieldNames);
        }

        public SolrSelectQuery<TKey, TEntity, TResult> Take(int count)
        {
            return new SolrSelectQuery<TKey, TEntity, TResult>(_query.Take(count), _selector, _fieldNames);
        }

        public QueryBuilder ToQueryBuilder()
        {
            return _query.ToQueryBuilder(GetFieldList());
        }

        public async Task<List<TResult>> ToListAsync(CancellationToken cancellationToken = default)
        {
            var response = await _query.GetAsync(ToQueryBuilder(), cancellationToken).ConfigureAwait(false);
            return response.Response.Docs.Select(_selector).ToList();
        }

        public async Task<TResult?> FirstOrDefaultAsync(CancellationToken cancellationToken = default)
        {
            var firstPage = await Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
            return firstPage.FirstOrDefault();
        }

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
