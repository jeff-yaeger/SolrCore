namespace SolrCore
{
    using System;
    using System.Globalization;
    using System.Linq;
    using System.Net.Http;
    using Connection;
    using Interceptors;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;
    using Microsoft.Extensions.Logging;
    using Serializer;

    public static class Extensions
    {
        public static SolrCoreBuilder AddSolrCore(this IServiceCollection serviceCollection, Action<SolrServerOptions> configure)
        {
            return serviceCollection.AddSolrCore(SolrCoreBuilder.DefaultServerName, configure);
        }

        public static SolrCoreBuilder AddSolrCore(this IServiceCollection serviceCollection, string serverName, Action<SolrServerOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(serviceCollection);
            ArgumentException.ThrowIfNullOrEmpty(serverName);
            ArgumentNullException.ThrowIfNull(configure);

            var options = new SolrServerOptions();
            configure(options);
            var baseAddress = options.BaseAddress ?? throw new ArgumentException("SolrServerOptions.BaseAddress is required.", nameof(configure));
            if (options.DefaultRows < 1)
            {
                throw new ArgumentException("SolrServerOptions.DefaultRows must be at least 1.", nameof(configure));
            }

            var serverAlreadyRegistered = serviceCollection.Any(descriptor => descriptor.IsKeyedService
                && descriptor.ServiceType == typeof(ISolrConnection)
                && Equals(descriptor.ServiceKey, serverName));
            if (serverAlreadyRegistered)
            {
                throw new InvalidOperationException($"A Solr server named '{serverName}' is already registered.");
            }

            var httpClientName = $"SolrCore:{serverName}";
            var httpClientBuilder = serviceCollection.AddHttpClient(httpClientName, httpClient =>
            {
                httpClient.BaseAddress = WithTrailingSlash(baseAddress);
                httpClient.Timeout = options.Timeout;
            });

            serviceCollection.AddKeyedSingleton<ISolrConnection>(serverName, (provider, _) => new SolrConnection(
                provider.GetRequiredService<IHttpClientFactory>(),
                httpClientName,
                provider.GetService<ILogger<SolrConnection>>()));
            serviceCollection.TryAddSingleton<ISolrSerializer, SolrSerializer>();
            serviceCollection.TryAddSingleton<ISolrWriteInterceptor, DoNothingSolrWriteInterceptor>();

            return new SolrCoreBuilder(serviceCollection, serverName, httpClientBuilder, options.DefaultRows);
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

        private static Uri WithTrailingSlash(Uri baseAddress)
        {
            return baseAddress.AbsoluteUri.EndsWith('/') ? baseAddress : new Uri(baseAddress.AbsoluteUri + "/");
        }
    }
}
