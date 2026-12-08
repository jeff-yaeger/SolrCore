namespace SolrCore.Models
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// An atomic update that set. Use it as a property value in the class passed to <c>UpdateAsync</c>.
    /// It's sent to Solr as <c>{"replaces the field's value. Set it to null to remove the field": value}</c>.
    /// </summary>
    public class Set : IUpdate
    {
        /// <summary>Creates the update.</summary>
        /// <param name="value">The value to use.</param>
        public Set(object? value)
        {
            Value = value;
        }

        /// <summary>The value to use.</summary>
        [SolrFieldName("set")]
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public object? Value { get; }
    }
}
