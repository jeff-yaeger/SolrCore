namespace SolrCore.Models
{
    using System.Text.Json.Serialization;
    using Serializer;

    [JsonConverter(typeof(ScoredDocumentConverterFactory))]
    public sealed class ScoredDocument<T>
    {
        public ScoredDocument(T document, double score)
        {
            Document = document;
            Score = score;
        }

        public T Document { get; }

        public double Score { get; }
    }
}
