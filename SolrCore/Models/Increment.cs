namespace SolrCore.Models
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// An atomic update that inc. Use it as a property value in the class passed to <c>UpdateAsync</c>.
    /// It's sent to Solr as <c>{"adds a number to a numeric field. Use a negative number to subtract": value}</c>.
    /// </summary>
    public class Increment : IUpdate
    {
        /// <summary>Creates the update.</summary>
        /// <param name="value">The value to use.</param>
        public Increment(object value)
        {
            Value = value;
        }

        /// <summary>The value to use.</summary>
        [SolrFieldName("inc")]
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public object Value { get; }
    }
}