namespace SolrCore.Grouping
{
    using System.Collections.Generic;
    using Models;

    public class GroupedField<T>
    {
        [SolrFieldName("matches")]
        public long Matches { get; set; }

        [SolrFieldName("ngroups")]
        public long? GroupCount { get; set; }

        [SolrFieldName("groups")]
        public List<DocumentGroup<T>> Groups { get; set; } = new List<DocumentGroup<T>>();
    }
}
