namespace SolrCore
{
    using System;

    /// <summary>Settings for one repository, given to <see cref="SolrCoreBuilder.AddSolrRepository{TKey, TEntity}(System.Action{SolrRepositoryOptions})"/>.</summary>
    public class SolrRepositoryOptions
    {
        /// <summary>The Solr core or collection the repository reads and writes. Required.</summary>
        public string CoreName { get; set; } = string.Empty;
        /// <summary>
        /// True to give added documents that implement <see cref="Models.ISolrId{TKey}"/> new ids until none is already in Solr.
        /// It costs an extra query for every 500 documents added, so it's off by default.
        /// </summary>
        public bool UseOverwriteProtection { get; set; }
        /// <summary>The commit used when a write doesn't pass one. Within one second by default.</summary>
        public SolrCommit DefaultCommit { get; set; } = SolrCommit.Within(TimeSpan.FromSeconds(1));
        /// <summary>How many documents a search returns when it doesn't say. Null uses the server's <see cref="SolrServerOptions.DefaultRows"/>.</summary>
        public int? DefaultRows { get; set; }
    }
}
