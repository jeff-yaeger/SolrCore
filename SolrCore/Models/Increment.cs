namespace SolrCore.Models
{
    using System.Text.Json.Serialization;

    public class Increment : IUpdate
    {
        public Increment(object value)
        {
            Value = value;
        }

        [SolrFieldName("inc")]
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public object Value { get; }
    }
}