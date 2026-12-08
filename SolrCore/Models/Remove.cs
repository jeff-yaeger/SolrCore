namespace SolrCore.Models
{
    using System.Text.Json.Serialization;

    public class Remove : IUpdate
    {
        public Remove(object value)
        {
            Value = value;
        }

        [SolrFieldName("remove")]
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public object Value { get; }
    }
}