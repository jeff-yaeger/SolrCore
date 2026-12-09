namespace SolrCore.Models
{
    /// <summary>
    /// A document that's marked inactive rather than removed when it's deleted. Call <c>SetStandardDefaults</c> in the type's static constructor
    /// so searches only return active documents.
    /// </summary>
    public interface ISolrSoftDelete
    {
        /// <summary>False once the document is deleted. Adding the document sets it to true.</summary>
        bool Active { get; set; }
    }
}
