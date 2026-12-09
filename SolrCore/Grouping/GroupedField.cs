namespace SolrCore.Grouping
{
    using System.Collections.Generic;
    using Models;

    /// <summary>The groups for one field.</summary>
    /// <typeparam name="T">The class each document is read into.</typeparam>
    public class GroupedField<T>
    {
        /// <summary>How many documents matched the search.</summary>
        [SolrFieldName("matches")]
        public long Matches { get; set; }

        /// <summary>How many groups there are in all, when the search asked for the count.</summary>
        [SolrFieldName("ngroups")]
        public long? GroupCount { get; set; }

        /// <summary>The groups returned.</summary>
        [SolrFieldName("groups")]
        public List<DocumentGroup<T>> Groups { get; set; } = new List<DocumentGroup<T>>();
    }
}
