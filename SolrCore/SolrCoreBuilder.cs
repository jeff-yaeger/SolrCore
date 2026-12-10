namespace SolrCore
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json.Serialization.Metadata;
    using Connection;
    using HealthChecks;
    using Interceptors;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;
    using Microsoft.Extensions.Diagnostics.HealthChecks;
    using Repository;
    using Serializer;

    /// <summary>Adds repositories and settings to a Solr server registered with <c>AddSolrCore</c>.</summary>
    public sealed class SolrCoreBuilder
    {
        /// <summary>The name of the server registered without one.</summary>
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

        /// <summary>The services the server was added to.</summary>
        public IServiceCollection Services { get; }
        /// <summary>The server's name, or <see cref="DefaultServerName"/>.</summary>
        public string ServerName { get; }
        /// <summary>The HttpClient this server's requests go through. Add a login, retries or other handlers to it.</summary>
        public IHttpClientBuilder HttpClient { get; }

        /// <summary>Registers an <see cref="ISolrRepository{TKey, TEntity}"/> for a core on this server.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The class a document is read into and written from.</typeparam>
        /// <param name="coreName">The Solr core or collection.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="InvalidOperationException">A repository for this type is already registered without a service key.</exception>
        public SolrCoreBuilder AddSolrRepository<TKey, [DynamicallyAccessedMembers(DocumentMembers.Entity)] TEntity>(string coreName) where TEntity : class where TKey : IEquatable<TKey>
        {
            return AddSolrRepository<TKey, TEntity>(options => options.CoreName = coreName);
        }

        /// <summary>Registers an <see cref="ISolrRepository{TKey, TEntity}"/> for a core on this server, with its own settings.</summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The class a document is read into and written from.</typeparam>
        /// <param name="configure">Sets the core name and the repository's defaults.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentException">The core name is missing, the default commit is null, or the default rows are below 1.</exception>
        /// <exception cref="InvalidOperationException">A repository for this type is already registered without a service key.</exception>
        public SolrCoreBuilder AddSolrRepository<TKey, [DynamicallyAccessedMembers(DocumentMembers.Entity)] TEntity>(Action<SolrRepositoryOptions> configure) where TEntity : class where TKey : IEquatable<TKey>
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

        /// <summary>
        /// Registers a keyed <see cref="ISolrRepository{TKey, TEntity}"/>, so the same type can be used with a second core. Inject it with <c>[FromKeyedServices]</c>.
        /// </summary>
        /// <typeparam name="TKey">The type of the document id.</typeparam>
        /// <typeparam name="TEntity">The class a document is read into and written from.</typeparam>
        /// <param name="serviceKey">The key to inject the repository with.</param>
        /// <param name="configure">Sets the core name and the repository's defaults.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentException">The core name is missing, the default commit is null, or the default rows are below 1.</exception>
        /// <exception cref="InvalidOperationException">A repository for this type is already registered with this key.</exception>
        public SolrCoreBuilder AddSolrRepository<TKey, [DynamicallyAccessedMembers(DocumentMembers.Entity)] TEntity>(object serviceKey, Action<SolrRepositoryOptions> configure) where TEntity : class where TKey : IEquatable<TKey>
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
        /// <summary>
        /// Adds an ASP.NET Core health check that pings every core registered on this server, including cores added after this call.
        /// Without cores it checks that the server answers. It uses <see cref="HttpClient"/>, so a login added there applies.
        /// </summary>
        /// <param name="name">The check's name. Defaults to <c>solr</c>, or <c>solr-{server name}</c> for a named server.</param>
        /// <param name="failureStatus">The status to report when a core doesn't answer. Defaults to Unhealthy.</param>
        /// <param name="tags">Tags to filter health checks by.</param>
        /// <param name="timeout">How long the check can take.</param>
        /// <returns>This builder.</returns>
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

        /// <summary>Replaces the JSON serializer for every Solr server in the app.</summary>
        /// <typeparam name="TSerializer">The serializer to use.</typeparam>
        /// <returns>This builder.</returns>
        public SolrCoreBuilder UseSerializer<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TSerializer>() where TSerializer : class, ISolrSerializer
        {
            Services.Replace(ServiceDescriptor.Singleton<ISolrSerializer, TSerializer>());
            return this;
        }

#if NET9_0_OR_GREATER
        /// <summary>
        /// Reads and writes documents through a System.Text.Json source-generated context instead of reflection, for every Solr server in the app.
        /// An app published with Native AOT needs it. The context lists the response type of each document, like <c>[JsonSerializable(typeof(SolrResponse&lt;Item&gt;))]</c>.
        /// </summary>
        /// <param name="typeInfoResolver">The app's <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="typeInfoResolver"/> is null.</exception>
        public SolrCoreBuilder UseJsonContext(IJsonTypeInfoResolver typeInfoResolver)
        {
            ArgumentNullException.ThrowIfNull(typeInfoResolver);
            Services.Replace(ServiceDescriptor.Singleton<ISolrSerializer>(new SolrSerializer(typeInfoResolver)));
            return this;
        }
#endif

        /// <summary>Runs an interceptor before every add, update and delete, for every Solr server in the app.</summary>
        /// <typeparam name="TInterceptor">The interceptor to use.</typeparam>
        /// <returns>This builder.</returns>
        public SolrCoreBuilder UseWriteInterceptor<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TInterceptor>() where TInterceptor : class, ISolrWriteInterceptor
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

        private SolrRepository<TKey, TEntity> CreateRepository<TKey, [DynamicallyAccessedMembers(DocumentMembers.Entity)] TEntity>(IServiceProvider provider, SolrRepositoryOptions options) where TEntity : class where TKey : IEquatable<TKey>
        {
            return new SolrRepository<TKey, TEntity>(
                options,
                provider.GetRequiredKeyedService<ISolrConnection>(ServerName),
                provider.GetRequiredService<ISolrSerializer>(),
                provider.GetRequiredService<ISolrWriteInterceptor>());
        }
    }
}
