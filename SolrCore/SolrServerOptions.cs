namespace SolrCore
{
    using System;

    /// <summary>Settings for one Solr server, given to <see cref="Extensions.AddSolrCore(Microsoft.Extensions.DependencyInjection.IServiceCollection, System.Action{SolrServerOptions})"/>.</summary>
    public class SolrServerOptions
    {
        /// <summary>The number of rows Solr returns when a search doesn't say.</summary>
        public const int SolrDefaultRows = 10;

        /// <summary>The server's address without <c>/solr</c>, for example <c>http://localhost:8983/</c>. Required.</summary>
        public Uri? BaseAddress { get; set; }
        /// <summary>How many documents a search returns when it doesn't say, for every repository on this server. 10 by default.</summary>
        public int DefaultRows { get; set; } = SolrDefaultRows;
        /// <summary>How long a request can take before it's cancelled. 100 seconds by default.</summary>
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(100);
    }
}
