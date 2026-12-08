namespace SolrCore
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using Connection;
    using HealthChecks;
    using Interceptors;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;
    using Microsoft.Extensions.Diagnostics.HealthChecks;
    using Repository;
    using Serializer;

    public sealed class SolrCoreBuilder
    {
        public const string DefaultServerName = "Default";

        private readonly List<string> _coreNames = new List<string>();
        private readonly int _serverDefaultRows;

        internal SolrCoreBuilder(IServiceCollection services, string serverName, IHttpClientBuilder httpClient, int serverDefaultRows)
        {
            Services = services;
            ServerName = serverName;
            HttpClient = httpClient;
            _serverDefaultRows = serverDefaultRows;
        }

        public IServiceCollection Services { get; }
        public string ServerName { get; }
        public IHttpClientBuilder HttpClient { get; }

        public SolrCoreBuilder AddSolrRepository<TKey, TEntity>(string coreName) where TEntity : class where TKey : IEquatable<TKey>
        {
            return AddSolrRepository<TKey, TEntity>(options => options.CoreName = coreName);
        }

        public SolrCoreBuilder AddSolrRepository<TKey, TEntity>(Action<SolrRepositoryOptions> configure) where TEntity : class where TKey : IEquatable<TKey>
        {
            var options = CreateRepositoryOptions(configure);
            var alreadyRegistered = Services.Any(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == typeof(ISolrRepository<TKey, TEntity>));
            if (alreadyRegistered)
            {
                throw new InvalidOperationException(
                    $"ISolrRepository<{typeof(TKey).Name}, {typeof(TEntity).Name}> is already registered. Register another core for the same type with a service key.");
            }

            Services.AddSingleton<ISolrRepository<TKey, TEntity>>(provider => CreateRepository<TKey, TEntity>(provider, options));
            return this;
        }

        public SolrCoreBuilder AddSolrRepository<TKey, TEntity>(object serviceKey, Action<SolrRepositoryOptions> configure) where TEntity : class where TKey : IEquatable<TKey>
        {
            ArgumentNullException.ThrowIfNull(serviceKey);
            var options = CreateRepositoryOptions(configure);
            var alreadyRegistered = Services.Any(descriptor => descriptor.IsKeyedService
                && Equals(descriptor.ServiceKey, serviceKey)
                && descriptor.ServiceType == typeof(ISolrRepository<TKey, TEntity>));
            if (alreadyRegistered)
            {
                throw new InvalidOperationException(
                    $"ISolrRepository<{typeof(TKey).Name}, {typeof(TEntity).Name}> is already registered with the service key '{serviceKey}'.");
            }

            Services.AddKeyedSingleton<ISolrRepository<TKey, TEntity>>(serviceKey, (provider, _) => CreateRepository<TKey, TEntity>(provider, options));
            return this;
        }

        // The check pings every core registered on this server, including ones added after this call, through the same HttpClient the repositories use.
        public SolrCoreBuilder AddHealthCheck(string? name = null, HealthStatus? failureStatus = null, IEnumerable<string>? tags = null, TimeSpan? timeout = null)
        {
            var checkName = name ?? (ServerName == DefaultServerName ? "solr" : $"solr-{ServerName}");
            var httpClientName = HttpClient.Name;
            var coreNames = _coreNames;
            Services.AddHealthChecks().Add(new HealthCheckRegistration(
                checkName,
                provider => new SolrHealthCheck(provider.GetRequiredService<IHttpClientFactory>(), httpClientName, coreNames),
                failureStatus,
                tags,
                timeout));
            return this;
        }

        public SolrCoreBuilder UseSerializer<TSerializer>() where TSerializer : class, ISolrSerializer
        {
            Services.Replace(ServiceDescriptor.Singleton<ISolrSerializer, TSerializer>());
            return this;
        }

        public SolrCoreBuilder UseWriteInterceptor<TInterceptor>() where TInterceptor : class, ISolrWriteInterceptor
        {
            Services.Replace(ServiceDescriptor.Singleton<ISolrWriteInterceptor, TInterceptor>());
            return this;
        }

        private SolrRepositoryOptions CreateRepositoryOptions(Action<SolrRepositoryOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            var options = new SolrRepositoryOptions();
            configure(options);

            if (string.IsNullOrWhiteSpace(options.CoreName))
            {
                throw new ArgumentException("SolrRepositoryOptions.CoreName is required.", nameof(configure));
            }

            if (options.DefaultCommit == null)
            {
                throw new ArgumentException("SolrRepositoryOptions.DefaultCommit cannot be null.", nameof(configure));
            }

            if (options.DefaultRows < 1)
            {
                throw new ArgumentException("SolrRepositoryOptions.DefaultRows must be at least 1.", nameof(configure));
            }

            options.DefaultRows ??= _serverDefaultRows;
            _coreNames.Add(options.CoreName);
            return options;
        }

        private SolrRepository<TKey, TEntity> CreateRepository<TKey, TEntity>(IServiceProvider provider, SolrRepositoryOptions options) where TEntity : class where TKey : IEquatable<TKey>
        {
            return new SolrRepository<TKey, TEntity>(
                options,
                provider.GetRequiredKeyedService<ISolrConnection>(ServerName),
                provider.GetRequiredService<ISolrSerializer>(),
                provider.GetRequiredService<ISolrWriteInterceptor>());
        }
    }
}
