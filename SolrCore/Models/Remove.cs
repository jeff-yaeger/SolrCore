namespace SolrCore.Models
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// An atomic update that remove. Use it as a property value in the class passed to <c>UpdateAsync</c>.
    /// It's sent to Solr as <c>{"removes every copy of a value, or a list of values, from a multivalued field": value}</c>.
    /// </summary>
    public class Remove : IUpdate
    {
        /// <summary>Creates the update.</summary>
        /// <param name="value">The value to use.</param>
        public Remove(object value)
        {
            Value = value;
        }

        /// <summary>The value to use.</summary>
        [SolrFieldName("remove")]
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public object Value { get; }
    }
}