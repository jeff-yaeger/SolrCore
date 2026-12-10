namespace SolrCore.Models
{
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using System.Reflection;
    using Query;
    using QueryBuilder;

    /// <summary>
    /// A base class for documents. It maps properties to Solr field names through <see cref="SolrFieldNameAttribute"/>, so queries can use property names,
    /// and holds the type's default queries.
    /// </summary>
    /// <typeparam name="T">The document class itself.</typeparam>
    public abstract class SolrEntity<[DynamicallyAccessedMembers(DocumentMembers.Document)] T> where T : class
    {
        /// <summary>Solr field names by property name, for every property with <see cref="SolrFieldNameAttribute"/>.</summary>
        public static readonly IDictionary<string, string> Translations;
        /// <summary>Queries added as filters to every search of the type. Add to it in the type's static constructor.</summary>
        public static readonly IList<DefaultQuery> DefaultQueries = new List<DefaultQuery>();

        static SolrEntity()
        {
            Translations = new ConcurrentDictionary<string, string>(typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(property => (property.Name, Attribute: property.GetCustomAttribute<SolrFieldNameAttribute>()))
                .Where(property => property.Attribute != null)
                .ToDictionary(property => property.Name, property => property.Attribute!.Name));
        }

        /// <summary>Finds the Solr field name for a property.</summary>
        /// <param name="propertyName">The property name.</param>
        /// <returns>The Solr field name, or <paramref name="propertyName"/> when the property has none.</returns>
        public static string GetFieldName(string propertyName)
        {
            return Translations.TryGetValue(propertyName, out var fieldName) ? fieldName : propertyName;
        }

        /// <summary>Adds the standard default queries. For a type that implements <see cref="ISolrSoftDelete"/>, that's a filter for active documents. Call it in the type's static constructor.</summary>
        protected static void SetStandardDefaults()
        {
            if (typeof(ISolrSoftDelete).IsAssignableFrom(typeof(T)))
            {
                DefaultQueries.Add(new DefaultQuery(QueryOperator.And, new ByField(nameof(ISolrSoftDelete.Active), true.ToSolrValue())));
            }
        }
    }
}
