namespace SolrCoreIntegrationTests
{
    using System.Net;
    using System.Net.Http.Headers;
    using System.Text;
    using Microsoft.Extensions.DependencyInjection;
    using Models;
    using SolrCore;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    public class AuthenticationTests
    {
        private const string UserName = "solr";
        private const string Password = "SolrRocks";

        private static readonly Uri Address = new(Environment.GetEnvironmentVariable("SOLRCORE_AUTH_SOLR_URL") ?? "http://localhost:8985/");

        [OneTimeSetUp]
        public async Task WaitForSolrAsync()
        {
            var pingAddress = new Uri(Address, $"solr/{SolrServer.CoreName}/admin/ping");
            await SolrServer.WaitForSolrAsync(pingAddress, "docker compose up -d solr-auth", response => response.StatusCode == HttpStatusCode.Unauthorized);
        }

        [Test]
        public async Task AddAsync_ThenGetAsync_WithCredentials_ReturnsTheDocument()
        {
            using var provider = CreateServices(UserName, Password);
            var products = provider.GetRequiredService<ISolrRepository<string, Product>>();
            var product = new Product { Tag = Guid.NewGuid().ToString("N"), Name = "Locked" };

            await products.AddAsync(product, SolrCommit.Soft);
            var response = await products.GetAsync(new QueryBuilder(new Q(new ByField(nameof(Product.Tag), product.Tag))));

            Assert.That(response.Response.Docs.Select(found => found.Id), Is.EqualTo(new[] { product.Id }));
        }

        [Test]
        public async Task GetAsync_WithoutCredentials_ThrowsSolrExceptionWithUnauthorized()
        {
            using var provider = CreateServices();
            var products = provider.GetRequiredService<ISolrRepository<string, Product>>();

            var exception = await Assert.ThrowsAsync<SolrException>(() => products.GetAsync(new QueryBuilder()));

            Assert.That(exception?.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task AddAsync_WithTheWrongPassword_ThrowsSolrExceptionWithUnauthorized()
        {
            using var provider = CreateServices(UserName, "wrong password");
            var products = provider.GetRequiredService<ISolrRepository<string, Product>>();

            var exception = await Assert.ThrowsAsync<SolrException>(() => products.AddAsync(new Product { Name = "Not allowed" }));

            Assert.That(exception?.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        private static ServiceProvider CreateServices(string? userName = null, string? password = null)
        {
            var services = new ServiceCollection();
            var solr = services.AddSolrCore(options => options.BaseAddress = Address)
                .AddSolrRepository<string, Product>(SolrServer.CoreName);

            if (userName != null)
            {
                var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}"));
                solr.HttpClient.ConfigureHttpClient(client => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials));
            }

            return services.BuildServiceProvider();
        }
    }
}
