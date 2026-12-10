namespace SolrCore.QueryBuilder
{
    /// <summary>What collapsing does with documents that have no value in the collapsed field.</summary>
    public enum CollapseMissing
    {
        /// <summary>Keeps every one of them, as if each had a value of its own.</summary>
        KeepEach,

        /// <summary>Keeps one of them, as if they shared a value.</summary>
        KeepOne,

        /// <summary>Leaves them out of the results. This is what Solr does on its own.</summary>
        LeaveOut
    }
}
