namespace SolrCore.Models
{
    using System.Text.Json.Serialization;

    public class Set : IUpdate
    {
        public Set(object? value)
        {
            Value = value;
        }

        [SolrFieldName("set")]
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public object? Value { get; }
    }
}
