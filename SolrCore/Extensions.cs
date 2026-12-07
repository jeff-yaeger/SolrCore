namespace SolrCore
{
    using System;
    using System.Globalization;
    using Connection;
    using Interceptors;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;
    using Repository;
    using Serializer;

    public static class Extensions
    {
        public static IServiceCollection AddSolrCore<TKey, TEntity>(this IServiceCollection serviceCollection, string coreName, bool useOverwriteProtection = false) where TEntity : class where TKey : IEquatable<TKey>
        {
            serviceCollection.AddSingleton<ISolrRepository<TKey, TEntity>, SolrRepository<TKey, TEntity>>();
            SolrRepository<TKey, TEntity>.SetCoreName(coreName);
            SolrRepository<TKey, TEntity>.SetOverwriteProtection(useOverwriteProtection);
            return serviceCollection;
        }

        public static IServiceCollection AddSolr(this IServiceCollection serviceCollection, Type? serializer = null)
        {
            serviceCollection.AddSingleton<ISolrConnection, SolrConnection>();
            serviceCollection.TryAddSingleton<ISolrWriteInterceptor, DoNothingSolrWriteInterceptor>();

            if (serializer != null && typeof(ISolrSerializer).IsAssignableFrom(serializer))
            {
                serviceCollection.AddSingleton(typeof(ISolrSerializer), serializer);
            }
            else
            {
                serviceCollection.AddSingleton<ISolrSerializer, SolrSerializer>();
            }

            return serviceCollection;
        }

        public static string ToSolrValue(this bool value)
        {
            return value ? "true" : "false";
        }

        public static string ToSolrValue(this DateTime value)
        {
            var utcValue = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;
            return utcValue.ToString(Constants.SolrDateFormat, CultureInfo.InvariantCulture);
        }

        public static string ToSolrValue(this DateTime? value)
        {
            return value.HasValue ? value.Value.ToSolrValue() : string.Empty;
        }
    }
}
