namespace SolrCore.Models
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// An atomic update that add-distinct. Use it as a property value in the class passed to <c>UpdateAsync</c>.
    /// It's sent to Solr as <c>{"adds values to a multivalued field that it doesn't already have": value}</c>.
    /// </summary>
    public class AddDistinct : IUpdate
    {
        /// <summary>Creates the update.</summary>
        /// <param name="value">The value to use.</param>
        public AddDistinct(object value)
        {
            Value = value;
        }

        /// <summary>The value to use.</summary>
        [SolrFieldName("add-distinct")]
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public object Value { get; }
    }
}