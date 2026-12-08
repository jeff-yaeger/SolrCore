namespace SolrCoreWeb.Data
{
    using System.Security.Claims;
    using EntityDefaults;
    using EntityModels;

    public class EntitySetter : IEntitySetter
    {
        private readonly IHttpContextAccessor _accessor;

        public EntitySetter(IHttpContextAccessor accessor)
        {
            _accessor = accessor;
        }

        public void Set(EntityTransaction entityTransaction)
        {
            var id = GetCurrentUsersId();
            if (entityTransaction.Entity is IOnAdd<string> or IOnUpdate<string> or IOnDelete<string>)
            {
                entityTransaction.SetDefaults(id);
            }
            else
            {
                var defaultDataSetters = GetDefaultDataSetters(id);
                SetDefaults(entityTransaction, defaultDataSetters);
            }
        }

        public async Task SetAsync(EntityTransaction entityTransaction)
        {
            await Task.Run(() => Set(entityTransaction));
        }

        public void SetRange(IEnumerable<EntityTransaction> entities)
        {
            var id = GetCurrentUsersId();
            var defaultDataSetters = GetDefaultDataSetters(id);
            foreach (var entityTransaction in entities)
            {
                if (entityTransaction.Entity is IOnAdd<string> or IOnUpdate<string> or IOnDelete<string>)
                {
                    entityTransaction.SetDefaults(id);
                }
                else
                {
                    SetDefaults(entityTransaction, defaultDataSetters);
                }
            }
        }

        public async Task SetRangeAsync(IEnumerable<EntityTransaction> entities)
        {
            await Task.Run(() => SetRange(entities));
        }

        private static IDefaultEntitySetter[] GetDefaultDataSetters(string? id)
        {
            var defaultDataSetters = new IDefaultEntitySetter[]
            {
                new SoftDeleteSetter(),
                new CreateDateSetter(),
                new CreatedUserIdSetter<string?>(id),
                new LastUpdateDateSetter(),
                new LastUpdatedUserIdSetter<string?>(id),
                new NormalizeNameSetter()
            };
            return defaultDataSetters;
        }

        private static void SetDefaults(EntityTransaction entityTransaction, IEnumerable<IDefaultEntitySetter> defaultDataSetters)
        {
            foreach (var setter in defaultDataSetters)
            {
                setter.Set(entityTransaction);
            }
        }

        private string? GetCurrentUsersId()
        {
            return _accessor?.HttpContext?.User?.Claims.FirstOrDefault(x => x.Type == ClaimTypes.NameIdentifier)?.Value;
        }
    }
}