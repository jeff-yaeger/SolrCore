namespace SolrCorePackageTests
{
    using EntityDefaults;

    public class PackageEntitySetter : IEntitySetter
    {
        public const string UserId = "package-test-user";

        public void Set(EntityTransaction entityTransaction)
        {
            entityTransaction.SetDefaults(UserId);
        }

        public Task SetAsync(EntityTransaction entityTransaction)
        {
            Set(entityTransaction);
            return Task.CompletedTask;
        }

        public void SetRange(IEnumerable<EntityTransaction> entities)
        {
            foreach (var entityTransaction in entities)
            {
                Set(entityTransaction);
            }
        }

        public Task SetRangeAsync(IEnumerable<EntityTransaction> entities)
        {
            SetRange(entities);
            return Task.CompletedTask;
        }
    }
}
