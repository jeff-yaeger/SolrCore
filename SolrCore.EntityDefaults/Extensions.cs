namespace SolrCore.EntityDefaults
{
    using global::EntityDefaults;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;

    /// <summary>Adds EbaSoft.EntityDefaults to SolrCore.</summary>
    public static class Extensions
    {
        /// <summary>Runs an entity setter before every add, update and delete, so created and updated values are filled in.</summary>
        /// <typeparam name="TEntitySetter">The entity setter to use.</typeparam>
        /// <param name="builder">The SolrCore builder.</param>
        /// <returns>The builder.</returns>
        public static SolrCoreBuilder AddEntityDefaults<TEntitySetter>(this SolrCoreBuilder builder) where TEntitySetter : class, IEntitySetter
        {
            builder.Services.Replace(ServiceDescriptor.Singleton<IEntitySetter, TEntitySetter>());
            return builder.UseWriteInterceptor<EntityDefaultsWriteInterceptor>();
        }
    }
}
