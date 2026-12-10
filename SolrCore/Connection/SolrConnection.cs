namespace SolrCore.Connection
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Abstractions;

    /// <summary>The <see cref="ISolrConnection"/> that <c>AddSolrCore</c> registers. Requests are logged at Debug and traced under <see cref="SolrCoreTracing.ActivitySourceName"/>.</summary>
    public class SolrConnection : ISolrConnection
    {
        private const int MaximumErrorLength = 1000;
        private const string SelectHandler = "select";
        private const string SpellCheckSection = "\"spellcheck\":";
        private const string SpellCheckTextParameter = "spellcheck.q";
        private static readonly Regex HtmlTitle = new Regex(@"<title>\s*(.*?)\s*</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex HtmlComments = new Regex("<!--.*?-->", RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex HtmlTags = new Regex("<[^>]*>", RegexOptions.Compiled);
        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.Compiled);
        private static readonly Regex ParameterName = new Regex(@"^[A-Za-z_][A-Za-z0-9_.]*$", RegexOptions.Compiled);
        private static readonly Regex FieldNameStart = new Regex(@"^[^:\s""]{1,50}", RegexOptions.Compiled);

        private readonly IHttpClientFactory _factory;
        private readonly string _httpClientName;
        private readonly ILogger<SolrConnection> _logger;

        /// <summary>Creates a connection that sends requests through a named HttpClient.</summary>
        /// <param name="factory">Creates the HttpClient.</param>
        /// <param name="httpClientName">The name of the HttpClient to use.</param>
        /// <param name="logger">Logs each request at Debug, and a warning for a QueryBuilder part that isn't a Solr parameter or for a spell check the core isn't set up for.</param>
        /// <exception cref="ArgumentException"><paramref name="httpClientName"/> is empty.</exception>
        public SolrConnection(IHttpClientFactory factory, string httpClientName, ILogger<SolrConnection>? logger = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(httpClientName);
            _factory = factory;
            _httpClientName = httpClientName;
            _logger = logger ?? NullLogger<SolrConnection>.Instance;
        }

        /// <inheritdoc />
        public async Task PostAsync(string body, string coreName, SolrCommit commit, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrEmpty(body);
            ArgumentException.ThrowIfNullOrEmpty(coreName);
            ArgumentNullException.ThrowIfNull(commit);

            var requestPath = $"solr/{coreName}/update{commit.ToQueryString()}";
            _logger.LogDebug("Posting to Solr {RequestPath}: {Body}", requestPath, body);

            var client = GetClient();
            using var activity = SolrActivities.Start("update", coreName, client.BaseAddress);
            try
            {
                using var content = new StringContent(body, Encoding.UTF8, "application/json");
                using var response = await client.PostAsync(requestPath, content, cancellationToken).ConfigureAwait(false);
                SolrActivities.SetStatusCode(activity, response.StatusCode);
                await ThrowIfFailedAsync(response, requestPath, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                SolrActivities.SetError(activity, exception);
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<string> QueryAsync(IReadOnlyList<KeyValuePair<string, string>> parameters, string coreName, CancellationToken cancellationToken = default)
        {
            return await QueryAsync(parameters, coreName, SelectHandler, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<string> QueryAsync(IReadOnlyList<KeyValuePair<string, string>> parameters, string coreName, string handlerName, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(parameters);
            ArgumentException.ThrowIfNullOrEmpty(coreName);
            ArgumentException.ThrowIfNullOrEmpty(handlerName);

            var requestPath = $"solr/{coreName}/{handlerName}";
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                var readableParameters = string.Join("&", parameters.Select(parameter => $"{parameter.Key}={parameter.Value}"));
                _logger.LogDebug("Querying Solr {RequestPath}: {Parameters}", requestPath, readableParameters);
            }

            WarnAboutIgnoredParts(parameters);

            var client = GetClient();
            using var activity = SolrActivities.Start(handlerName, coreName, client.BaseAddress);
            try
            {
                using var content = new FormUrlEncodedContent(parameters);
                using var response = await client.PostAsync(requestPath, content, cancellationToken).ConfigureAwait(false);
                SolrActivities.SetStatusCode(activity, response.StatusCode);
                await ThrowIfFailedAsync(response, requestPath, cancellationToken).ConfigureAwait(false);
                var responseContent = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                if (!LooksLikeJson(responseContent))
                {
                    throw new SolrException(response.StatusCode, requestPath, $"The response was not JSON: {ReadSolrErrorMessage(responseContent, response.ReasonPhrase)}");
                }

                WarnIfSpellCheckIsMissing(parameters, responseContent, coreName);
                return responseContent;
            }
            catch (Exception exception)
            {
                SolrActivities.SetError(activity, exception);
                throw;
            }
        }

        // A query like ByField placed straight in a QueryBuilder, instead of inside Q or FQ, becomes a parameter whose name is the query, and Solr ignores it.
        // Only the start is logged, which is usually the field name, because the rest can hold user data.
        private void WarnAboutIgnoredParts(IReadOnlyList<KeyValuePair<string, string>> parameters)
        {
            foreach (var parameter in parameters)
            {
                if (!ParameterName.IsMatch(parameter.Key))
                {
                    var start = FieldNameStart.Match(parameter.Key).Value;
                    _logger.LogWarning(
                        "Solr ignores a part of this search that starts with \"{Start}\", because it isn't a Solr parameter. Put queries like ByField, Raw or SameOperatorQuery inside Q or FQ.",
                        start);
                }
            }
        }

        // Solr skips spell check without an error when the handler doesn't run the spellcheck component. It also skips text without any words, like "!!!".
        // Quotes inside values are escaped in JSON, so the section name with its quotes can only match a key.
        private void WarnIfSpellCheckIsMissing(IReadOnlyList<KeyValuePair<string, string>> parameters, string responseContent, string coreName)
        {
            var spellCheckText = parameters.Where(parameter => parameter.Key == SpellCheckTextParameter).Select(parameter => parameter.Value).FirstOrDefault();
            if (spellCheckText == null || !spellCheckText.Any(char.IsLetterOrDigit) || responseContent.Contains(SpellCheckSection, StringComparison.Ordinal))
            {
                return;
            }

            _logger.LogWarning(
                "Solr returned no spell check results, because the /select handler of {CoreName} doesn't run the spellcheck component. The Spell checking section of SolrCore's README shows how to add it.",
                coreName);
        }

        private static bool LooksLikeJson(string content)
        {
            var trimmedContent = content.TrimStart();
            return trimmedContent.StartsWith('{') || trimmedContent.StartsWith('[');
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

            var readableContent = responseContent.TrimStart().StartsWith('<') ? ReadHtmlText(responseContent) : responseContent.Trim();
            if (string.IsNullOrWhiteSpace(readableContent))
            {
                return reasonPhrase ?? string.Empty;
            }

            return readableContent.Length <= MaximumErrorLength ? readableContent : readableContent[..MaximumErrorLength];
        }

        private static string ReadHtmlText(string html)
        {
            var title = HtmlTitle.Match(html);
            if (title.Success && title.Groups[1].Value.Length > 0)
            {
                return WebUtility.HtmlDecode(title.Groups[1].Value);
            }

            var withoutComments = HtmlComments.Replace(html, " ");
            var withoutTags = HtmlTags.Replace(withoutComments, " ");
            return WebUtility.HtmlDecode(Whitespace.Replace(withoutTags, " ").Trim());
        }

        private static string? TryReadJsonErrorMessage(string responseContent)
        {
            try
            {
                using var document = JsonDocument.Parse(responseContent);
                if (document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty("error", out var error))
                {
                    return ReadJsonErrorMessage(error);
                }

                return null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        // From Solr 10, SolrCloud's msg only names the shard that failed, and the shard's own message is in details. Solr 9 wrote both in msg.
        private static string? ReadJsonErrorMessage(JsonElement error)
        {
            if (error.ValueKind != JsonValueKind.Object
                || !error.TryGetProperty("msg", out var message)
                || message.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var text = message.GetString() ?? string.Empty;
            if (!error.TryGetProperty("details", out var details) || details.ValueKind != JsonValueKind.Array)
            {
                return text;
            }

            var shardMessages = details.EnumerateArray()
                .Where(detail => detail.ValueKind == JsonValueKind.Object && detail.TryGetProperty("remoteError", out _))
                .Select(detail => ReadJsonErrorMessage(detail.GetProperty("remoteError")))
                .OfType<string>()
                .Where(shardMessage => shardMessage.Length > 0 && !text.Contains(shardMessage, StringComparison.Ordinal))
                .Distinct()
                .ToList();
            return shardMessages.Count == 0 ? text : $"{text}: {string.Join("; ", shardMessages)}";
        }

        private HttpClient GetClient()
        {
            return _factory.CreateClient(_httpClientName);
        }
    }
}
