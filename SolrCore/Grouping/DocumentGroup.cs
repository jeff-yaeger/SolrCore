namespace SolrCore.Grouping
{
    using System.Text.Json.Serialization;
    using Models;
    using Serializer;

    public class DocumentGroup<T>
    {
        [SolrFieldName("groupValue")]
        [JsonConverter(typeof(SolrValueTextConverter))]
        public string? Value { get; set; }

        [SolrFieldName("doclist")]
        public DocResponse<T> DocList { get; set; } = new DocResponse<T>();
    }
}
