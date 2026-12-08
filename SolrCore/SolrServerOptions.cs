namespace SolrCore
{
    using System;

    public class SolrServerOptions
    {
        public const int SolrDefaultRows = 10;

        public Uri? BaseAddress { get; set; }
        public int DefaultRows { get; set; } = SolrDefaultRows;
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(100);
    }
}
