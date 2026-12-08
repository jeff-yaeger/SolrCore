namespace SolrCore.QueryBuilder
{
    /// <summary>How a <see cref="NestPath"/> is written.</summary>
    public enum NestPathStyle
    {
        /// <summary>The exact path, as in <c>+_nest_path_:/parts</c>.</summary>
        Plus,
        /// <summary>The path and everything below it, escaped for use inside quotes, as in <c>-_nest_path_:\\/parts\\/*</c>.</summary>
        Minus
    }
}