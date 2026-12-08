namespace SolrCore
{
    using System;

    public class SolrRepositoryOptions
    {
        public string CoreName { get; set; } = string.Empty;
        public bool UseOverwriteProtection { get; set; }
        public SolrCommit DefaultCommit { get; set; } = SolrCommit.Within(TimeSpan.FromSeconds(1));
        public int? DefaultRows { get; set; }
    }
}
