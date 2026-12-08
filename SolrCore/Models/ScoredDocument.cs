namespace SolrCore.Models
{
    using System.Text.Json.Serialization;
    using Serializer;

    /// <summary>A document with its relevance score, from a LINQ search that asks for scores.</summary>
    /// <typeparam name="T">The class the document is read into.</typeparam>
    [JsonConverter(typeof(ScoredDocumentConverterFactory))]
    public sealed class ScoredDocument<T>
    {
        /// <summary>Creates the scored document.</summary>
        /// <param name="document">The document.</param>
        /// <param name="score">Solr's relevance score.</param>
        public ScoredDocument(T document, double score)
        {
            Document = document;
            Score = score;
        }

        /// <summary>The document.</summary>
        public T Document { get; }

        /// <summary>Solr's relevance score. Higher means a better match.</summary>
        public double Score { get; }
    }
}
