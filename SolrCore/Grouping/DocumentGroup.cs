namespace SolrCore.Grouping
{
    using System.Text.Json.Serialization;
    using Models;
    using Serializer;

    /// <summary>The documents that share one value of the grouped field.</summary>
    /// <typeparam name="T">The class each document is read into.</typeparam>
    public class DocumentGroup<T>
    {
        /// <summary>The shared value, or null for documents without one.</summary>
        [SolrFieldName("groupValue")]
        [JsonConverter(typeof(SolrValueTextConverter))]
        public string? Value { get; set; }

        /// <summary>The group's documents, and how many there are in all.</summary>
        [SolrFieldName("doclist")]
        public DocResponse<T> DocList { get; set; } = new DocResponse<T>();
    }
}
