namespace SolrCoreIntegrationTests
{
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Diagnostics.HealthChecks;
    using Models;
    using SolrCore;

    public class HealthCheckTests
    {
        private const string MissingCoreName = "core_that_does_not_exist";

        [Test]
        public async Task AddHealthCheck_WhenEveryCoreAnswers_IsHealthy()
        {
            var report = await CheckAsync(solr => solr
                .AddSolrRepository<string, Product>(SolrServer.CoreName)
                .AddSolrRepository<string, Note>(SolrServer.ArchiveCoreName)
                .AddHealthCheck());

            Assert.Multiple(() =>
            {
                Assert.That(report.Entries["solr"].Status, Is.EqualTo(HealthStatus.Healthy));
                Assert.That(report.Entries["solr"].Description, Does.Contain(SolrServer.CoreName).And.Contain(SolrServer.ArchiveCoreName));
            });
        }

        [Test]
        public async Task AddHealthCheck_WhenACoreIsMissing_IsUnhealthyAndNamesThatCore()
        {
            var report = await CheckAsync(solr => solr
                .AddHealthCheck()
                .AddSolrRepository<string, Product>(SolrServer.CoreName)
                .AddSolrRepository<string, Note>(MissingCoreName));

            var entry = report.Entries["solr"];
            Assert.Multiple(() =>
            {
                Assert.That(entry.Status, Is.EqualTo(HealthStatus.Unhealthy));
                Assert.That(entry.Description, Does.Contain(MissingCoreName).And.Not.Contain($"solr/{SolrServer.CoreName}/"));
                Assert.That(entry.Data.Keys, Is.EqualTo(new[] { $"solr/{MissingCoreName}/admin/ping" }));
            });
        }

        [Test]
        public async Task AddHealthCheck_WithoutCores_ChecksThatTheServerAnswers()
        {
            var report = await CheckAsync(solr => solr.AddHealthCheck());

            Assert.That(report.Entries["solr"].Status, Is.EqualTo(HealthStatus.Healthy));
        }

        [Test]
        public async Task AddHealthCheck_WhenTheServerCantBeReached_ReportsTheFailureStatusYouChose()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSolrCore(options => options.BaseAddress = new Uri("http://localhost:1/"))
                .AddSolrRepository<string, Product>(SolrServer.CoreName)
                .AddHealthCheck(name: "search", failureStatus: HealthStatus.Degraded, tags: new[] { "ready" });
            using var provider = services.BuildServiceProvider();

            var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync(registration => registration.Tags.Contains("ready"));

            Assert.Multiple(() =>
            {
                Assert.That(report.Entries.Keys, Is.EqualTo(new[] { "search" }));
                Assert.That(report.Entries["search"].Status, Is.EqualTo(HealthStatus.Degraded));
                Assert.That(report.Entries["search"].Description, Does.Contain(SolrServer.CoreName));
            });
        }

        [Test]
        public async Task AddHealthCheck_OnTwoServers_GivesEachItsOwnCheck()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSolrCore(options => options.BaseAddress = SolrServer.Address)
                .AddSolrRepository<string, Product>(SolrServer.CoreName)
                .AddHealthCheck();
            services.AddSolrCore("Broken", options => options.BaseAddress = SolrServer.Address)
                .AddSolrRepository<string, Note>(MissingCoreName)
                .AddHealthCheck();
            using var provider = services.BuildServiceProvider();

            var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.Entries["solr"].Status, Is.EqualTo(HealthStatus.Healthy));
                Assert.That(report.Entries["solr-Broken"].Status, Is.EqualTo(HealthStatus.Unhealthy));
                Assert.That(report.Status, Is.EqualTo(HealthStatus.Unhealthy));
            });
        }

        private static async Task<HealthReport> CheckAsync(Action<SolrCoreBuilder> configure)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            configure(services.AddSolrCore(options => options.BaseAddress = SolrServer.Address));
            using var provider = services.BuildServiceProvider();
            return await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();
        }
    }
}
