namespace SolrCore.Serializer
{
    /// <summary>Turns documents into Solr JSON and back. Replace it with <see cref="SolrCoreBuilder.UseSerializer{TSerializer}"/>.</summary>
    public interface ISolrSerializer
    {
        /// <summary>Writes a value as JSON.</summary>
        /// <typeparam name="TValue">The type of the value.</typeparam>
        /// <param name="value">The value to write.</param>
        /// <returns>The JSON.</returns>
        string Serialize<TValue>(TValue value);
        /// <summary>Reads JSON into a value.</summary>
        /// <typeparam name="TValue">The type to read into.</typeparam>
        /// <param name="json">The JSON to read.</param>
        /// <returns>The value, or null when the JSON is <c>null</c>.</returns>
        TValue? Deserialize<TValue>(string json);
    }
}
