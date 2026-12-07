namespace SolrCore.Connection
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Abstractions;

    public class SolrConnection : ISolrConnection
    {
        private const int MaximumErrorLength = 1000;

        private readonly IHttpClientFactory _factory;
        private readonly string _httpClientName;
        private readonly ILogger<SolrConnection> _logger;

        public SolrConnection(IHttpClientFactory factory, string httpClientName, ILogger<SolrConnection>? logger = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(httpClientName);
            _factory = factory;
            _httpClientName = httpClientName;
            _logger = logger ?? NullLogger<SolrConnection>.Instance;
        }

        public async Task PostAsync(string body, string coreName, SolrCommit commit, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrEmpty(body);
            ArgumentException.ThrowIfNullOrEmpty(coreName);
            ArgumentNullException.ThrowIfNull(commit);

            var requestPath = $"solr/{coreName}/update{commit.ToQueryString()}";
            _logger.LogDebug("Posting to Solr {RequestPath}: {Body}", requestPath, body);

            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await GetClient().PostAsync(requestPath, content, cancellationToken).ConfigureAwait(false);
            await ThrowIfFailedAsync(response, requestPath, cancellationToken).ConfigureAwait(false);
        }

        public async Task<string> QueryAsync(IReadOnlyList<KeyValuePair<string, string>> parameters, string coreName, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(parameters);
            ArgumentException.ThrowIfNullOrEmpty(coreName);

            var requestPath = $"solr/{coreName}/select";
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                var readableParameters = string.Join("&", parameters.Select(parameter => $"{parameter.Key}={parameter.Value}"));
                _logger.LogDebug("Querying Solr {RequestPath}: {Parameters}", requestPath, readableParameters);
            }

            using var content = new FormUrlEncodedContent(parameters);
            using var response = await GetClient().PostAsync(requestPath, content, cancellationToken).ConfigureAwait(false);
            await ThrowIfFailedAsync(response, requestPath, cancellationToken).ConfigureAwait(false);
            return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }

        private static async Task ThrowIfFailedAsync(HttpResponseMessage response, string requestPath, CancellationToken cancellationToken)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new SolrException(response.StatusCode, requestPath, ReadSolrErrorMessage(responseContent, response.ReasonPhrase));
        }

        private static string ReadSolrErrorMessage(string responseContent, string? reasonPhrase)
        {
            var jsonErrorMessage = TryReadJsonErrorMessage(responseContent);
            if (jsonErrorMessage != null)
            {
                return jsonErrorMessage;
            }

            if (string.IsNullOrWhiteSpace(responseContent))
            {
                return reasonPhrase ?? string.Empty;
            }

            var trimmedContent = responseContent.Trim();
            return trimmedContent.Length <= MaximumErrorLength ? trimmedContent : trimmedContent[..MaximumErrorLength];
        }

        private static string? TryReadJsonErrorMessage(string responseContent)
        {
            try
            {
                using var document = JsonDocument.Parse(responseContent);
                if (document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty("error", out var error)
                    && error.TryGetProperty("msg", out var message))
                {
                    return message.GetString();
                }

                return null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private HttpClient GetClient()
        {
            return _factory.CreateClient(_httpClientName);
        }
    }
}
