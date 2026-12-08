namespace SolrCore.Models
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// An atomic update that add. Use it as a property value in the class passed to <c>UpdateAsync</c>.
    /// It's sent to Solr as <c>{"adds a value, or a list of values, to a multivalued field": value}</c>.
    /// </summary>
    public class Add : IUpdate
    {
        /// <summary>Creates the update.</summary>
        /// <param name="value">The value to use.</param>
        public Add(object value)
        {
            Value = value;
        }

        /// <summary>The value to use.</summary>
        [SolrFieldName("add")]
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public object Value { get; }
    }
}