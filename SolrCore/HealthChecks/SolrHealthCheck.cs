namespace SolrCore.HealthChecks
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Diagnostics.HealthChecks;

    internal sealed class SolrHealthCheck : IHealthCheck
    {
        private const string ServerPath = "solr/admin/info/system";

        private readonly IReadOnlyCollection<string> _coreNames;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly string _httpClientName;

        public SolrHealthCheck(IHttpClientFactory httpClientFactory, string httpClientName, IReadOnlyCollection<string> coreNames)
        {
            _httpClientFactory = httpClientFactory;
            _httpClientName = httpClientName;
            _coreNames = coreNames;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            var client = _httpClientFactory.CreateClient(_httpClientName);
            var paths = _coreNames.Count == 0
                ? new[] { ServerPath }
                : _coreNames.Distinct(StringComparer.Ordinal).Select(coreName => $"solr/{Uri.EscapeDataString(coreName)}/admin/ping").ToArray();

            var problems = await Task.WhenAll(paths.Select(path => FindProblemAsync(client, path, cancellationToken))).ConfigureAwait(false);
            var failures = paths.Zip(problems)
                .Where(result => result.Second != null)
                .ToDictionary(result => result.First, result => (object)result.Second!);

            if (failures.Count == 0)
            {
                return HealthCheckResult.Healthy($"Solr answered on {string.Join(", ", paths)}.");
            }

            var description = $"Solr didn't answer on {string.Join("; ", failures.Select(failure => $"{failure.Key} ({failure.Value})"))}.";
            return new HealthCheckResult(context.Registration.FailureStatus, description, data: failures);
        }

        private static async Task<string?> FindProblemAsync(HttpClient client, string path, CancellationToken cancellationToken)
        {
            try
            {
                using var response = await client.GetAsync(path, cancellationToken).ConfigureAwait(false);
                return response.IsSuccessStatusCode ? null : $"{(int)response.StatusCode} {response.ReasonPhrase}";
            }
            catch (HttpRequestException exception)
            {
                return exception.Message;
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return "timed out";
            }
        }
    }
}
