namespace SolrCore.Models
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>Names the Solr field a property is read from and written to, for example <c>[SolrFieldName("name_s")]</c>.</summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
    public sealed class SolrFieldNameAttribute : JsonAttribute
    {
        /// <summary>Names the Solr field.</summary>
        /// <param name="name">The Solr field name.</param>
        public SolrFieldNameAttribute(string name)
        {
            Name = name;
        }

        /// <summary>The Solr field name.</summary>
        public string Name { get; }
    }
}