namespace SolrCore
{
    using System;

    public class SolrServerOptions
    {
        public Uri? BaseAddress { get; set; }
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(100);
    }
}
