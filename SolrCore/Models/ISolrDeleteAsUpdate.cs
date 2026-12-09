namespace SolrCore.Models
{
    /// <summary>
    /// Marks an update class that a delete sends instead of removing the document. SolrCore creates one with the id and passes it to
    /// the write interceptor with <see cref="Interceptors.SolrWriteAction.Delete"/>, which fills in the rest, such as who deleted it and when.
    /// </summary>
    public interface ISolrDeleteAsUpdate
    {
    }
}
