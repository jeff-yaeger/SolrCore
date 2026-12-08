namespace SolrCore.Models
{
    using System.Text.Json.Serialization;

    public class AddDistinct : IUpdate
    {
        public AddDistinct(object value)
        {
            Value = value;
        }

        [SolrFieldName("add-distinct")]
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public object Value { get; }
    }
}