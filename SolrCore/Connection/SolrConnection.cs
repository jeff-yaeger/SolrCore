namespace SolrCore.Connection
{
    using System;
    using System.Net.Http;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    public class SolrConnection : ISolrConnection
    {
        private readonly IHttpClientFactory _factory;

        public SolrConnection(IHttpClientFactory factory)
        {
            _factory = factory;
        }

        public async Task<bool> PostAsync(string serialized, string coreName, bool commit = true, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrEmpty(coreName);

            if (string.IsNullOrEmpty(serialized))
            {
                return false;
            }

#if DEBUG
            Console.WriteLine($"Request: {serialized}");
#endif

            using var json = new StringContent(serialized, Encoding.UTF8, "application/json");
            var requestUri = $"solr/{coreName}/update?commit={commit.ToSolrValue()}";
            using var response = await GetClient().PostAsync(requestUri, json, cancellationToken).ConfigureAwait(false);
#if DEBUG
            await WriteFailureAsync(response, cancellationToken).ConfigureAwait(false);
#endif
            return response.IsSuccessStatusCode;
        }

        public async Task<string> GetAsync(string query, string coreName, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrEmpty(coreName);
            ArgumentException.ThrowIfNullOrEmpty(query);

#if DEBUG
            Console.WriteLine($"Query: {query}");
#endif

            var requestUri = $"solr/{coreName}/select{query}";
            using var response = await GetClient().GetAsync(requestUri, cancellationToken).ConfigureAwait(false);
#if DEBUG
            await WriteFailureAsync(response, cancellationToken).ConfigureAwait(false);
#endif
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            }

            return string.Empty;
        }

        private HttpClient GetClient()
        {
            return _factory.CreateClient("SolrCore");
        }

#if DEBUG
        private static async Task WriteFailureAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            Console.WriteLine($"Status Code: {response.StatusCode}");
            Console.WriteLine($"Reason: {response.ReasonPhrase}");
            Console.WriteLine($"Content: {await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)}");
        }
#endif
    }
}
