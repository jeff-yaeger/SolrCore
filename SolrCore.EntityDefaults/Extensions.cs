namespace SolrCore.EntityDefaults
{
    using global::EntityDefaults;
    using Interceptors;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;

    public static class Extensions
    {
        public static IServiceCollection AddSolrEntityDefaults<TEntitySetter>(this IServiceCollection serviceCollection) where TEntitySetter : class, IEntitySetter
        {
            serviceCollection.AddSingleton<IEntitySetter, TEntitySetter>();
            serviceCollection.Replace(ServiceDescriptor.Singleton<ISolrWriteInterceptor, EntityDefaultsWriteInterceptor>());
            return serviceCollection;
        }
    }
}
