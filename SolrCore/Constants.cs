namespace SolrCore
{
    /// <summary>Values SolrCore uses when talking to Solr.</summary>
    public static class Constants
    {
        /// <summary>The UTC date format Solr reads and writes, for use with <see cref="System.DateTime.ToString(string, System.IFormatProvider)"/>.</summary>
        public const string SolrDateFormat = "yyyy-MM-dd'T'HH:mm:ss.FFF'Z'";
    }
}
