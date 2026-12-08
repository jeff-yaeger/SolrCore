namespace SolrCore.Interceptors
{
    /// <summary>The kind of write an <see cref="ISolrWriteInterceptor"/> is running for.</summary>
    public enum SolrWriteAction
    {
        /// <summary>Documents are being added.</summary>
        Add = 1,
        /// <summary>Documents are being replaced or changed with atomic updates.</summary>
        Update = 2,
        /// <summary>Documents are being soft deleted, or deleted with an <see cref="Models.ISolrDeleteAsUpdate"/> update.</summary>
        Delete = 3
    }
}
