namespace SolrCore.Models
{
    using System.Text.Json.Serialization;

    public class Add : IUpdate
    {
        public Add(object value)
        {
            Value = value;
        }

        [SolrFieldName("add")]
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public object Value { get; }
    }
}