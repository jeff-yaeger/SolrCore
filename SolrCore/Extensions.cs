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

    /// <summary>Registers SolrCore with dependency injection, and writes values the way Solr reads them.</summary>
    public static class Extensions
    {
        /// <summary>
        /// Registers a Solr server. Add repositories for its cores to the builder this returns.
        /// </summary>
        /// <param name="serviceCollection">The services to add to.</param>
        /// <param name="configure">Sets the server's address and defaults.</param>
        /// <returns>A builder for the server's repositories and settings.</returns>
        /// <exception cref="ArgumentException">The address is missing, or the default rows are below 1.</exception>
        /// <exception cref="InvalidOperationException">A server with the default name is already registered.</exception>
        public static SolrCoreBuilder AddSolrCore(this IServiceCollection serviceCollection, Action<SolrServerOptions> configure)
        {
            return serviceCollection.AddSolrCore(SolrCoreBuilder.DefaultServerName, configure);
        }

        /// <summary>
        /// Registers another Solr server under a name, so one app can use several. Add repositories for its cores to the builder this returns.
        /// </summary>
        /// <param name="serviceCollection">The services to add to.</param>
        /// <param name="serverName">A name for the server, unique in the app.</param>
        /// <param name="configure">Sets the server's address and defaults.</param>
        /// <returns>A builder for the server's repositories and settings.</returns>
        /// <exception cref="ArgumentException">The address is missing, or the default rows are below 1.</exception>
        /// <exception cref="InvalidOperationException">A server with this name is already registered.</exception>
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
            serviceCollection.TryAddSingleton<ISolrSerializer>(_ => new SolrSerializer());
            serviceCollection.TryAddSingleton<ISolrWriteInterceptor, DoNothingSolrWriteInterceptor>();

            return new SolrCoreBuilder(serviceCollection, serverName, httpClientBuilder, options.DefaultRows);
        }

        /// <summary>Writes a boolean the way Solr reads it.</summary>
        /// <param name="value">The value to write.</param>
        /// <returns><c>true</c> or <c>false</c>.</returns>
        public static string ToSolrValue(this bool value)
        {
            return value ? "true" : "false";
        }

        /// <summary>Writes a date the way Solr reads it, in UTC. Local times are converted, and other times are taken as UTC.</summary>
        /// <param name="value">The value to write.</param>
        /// <returns>For example <c>2026-12-08T13:56:09.5Z</c>.</returns>
        public static string ToSolrValue(this DateTime value)
        {
            var utcValue = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;
            return utcValue.ToString(Constants.SolrDateFormat, CultureInfo.InvariantCulture);
        }

        /// <summary>Writes a date the way Solr reads it, in UTC, or an empty string for null.</summary>
        /// <param name="value">The value to write.</param>
        /// <returns>For example <c>2026-12-08T13:56:09.5Z</c>.</returns>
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
