namespace SolrCoreTests.Fakes
{
    using EntityDefaults;

    public class RecordingEntitySetter : IEntitySetter
    {
        public List<EntityTransaction> Transactions { get; } = new List<EntityTransaction>();

        public void Set(EntityTransaction entityTransaction)
        {
            Transactions.Add(entityTransaction);
        }

        public Task SetAsync(EntityTransaction entityTransaction)
        {
            Set(entityTransaction);
            return Task.CompletedTask;
        }

        public void SetRange(IEnumerable<EntityTransaction> entities)
        {
            Transactions.AddRange(entities);
        }

        public Task SetRangeAsync(IEnumerable<EntityTransaction> entities)
        {
            SetRange(entities);
            return Task.CompletedTask;
        }
    }
}
