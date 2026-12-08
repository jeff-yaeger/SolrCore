namespace SolrCore.Models
{
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Query;
    using QueryBuilder;

    public abstract class SolrEntity<T> where T : class
    {
        public static readonly IDictionary<string, string> Translations;
        public static readonly IList<DefaultQuery> DefaultQueries = new List<DefaultQuery>();

        static SolrEntity()
        {
            Translations = new ConcurrentDictionary<string, string>(typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(property => (property.Name, Attribute: property.GetCustomAttribute<SolrFieldNameAttribute>()))
                .Where(property => property.Attribute != null)
                .ToDictionary(property => property.Name, property => property.Attribute!.Name));
        }

        public static string GetFieldName(string propertyName)
        {
            return Translations.TryGetValue(propertyName, out var fieldName) ? fieldName : propertyName;
        }

        protected static void SetStandardDefaults()
        {
            if (typeof(ISolrSoftDelete).IsAssignableFrom(typeof(T)))
            {
                DefaultQueries.Add(new DefaultQuery(QueryOperator.And, new ByField(nameof(ISolrSoftDelete.Active), true.ToSolrValue())));
            }
        }
    }
}
