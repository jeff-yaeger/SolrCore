namespace SolrCore.EntityDefaults
{
    using global::EntityDefaults;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;

    public static class Extensions
    {
        public static SolrCoreBuilder AddEntityDefaults<TEntitySetter>(this SolrCoreBuilder builder) where TEntitySetter : class, IEntitySetter
        {
            builder.Services.Replace(ServiceDescriptor.Singleton<IEntitySetter, TEntitySetter>());
            return builder.UseWriteInterceptor<EntityDefaultsWriteInterceptor>();
        }
    }
}
