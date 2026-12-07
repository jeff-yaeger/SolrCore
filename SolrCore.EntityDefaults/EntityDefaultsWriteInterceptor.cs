namespace SolrCore.EntityDefaults
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using global::EntityDefaults;
    using Interceptors;

    public sealed class EntityDefaultsWriteInterceptor : ISolrWriteInterceptor
    {
        private readonly IEntitySetter _entitySetter;

        public EntityDefaultsWriteInterceptor(IEntitySetter entitySetter)
        {
            _entitySetter = entitySetter;
        }

        public async Task BeforeWriteAsync(IReadOnlyCollection<object> documents, SolrWriteAction action, CancellationToken cancellationToken)
        {
            var transactionState = ToTransactionState(action);
            var transactions = documents.Select(document => new EntityTransaction
            {
                Entity = document,
                State = transactionState
            }).ToArray();

            await _entitySetter.SetRangeAsync(transactions).ConfigureAwait(false);
        }

        private static TransactionState ToTransactionState(SolrWriteAction action)
        {
            return action switch
            {
                SolrWriteAction.Add => TransactionState.Add,
                SolrWriteAction.Update => TransactionState.Update,
                _ => TransactionState.Delete
            };
        }
    }
}
