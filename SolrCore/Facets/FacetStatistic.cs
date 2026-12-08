namespace SolrCore.Facets
{
    /// <summary>What a <see cref="StatFacet"/> works out.</summary>
    public enum FacetStatistic
    {
        /// <summary>The lowest value.</summary>
        Minimum,
        /// <summary>The highest value.</summary>
        Maximum,
        /// <summary>The mean of the values.</summary>
        Average,
        /// <summary>The total of the values.</summary>
        Sum,
        /// <summary>How many different values there are. On SolrCloud it becomes an estimate when a shard has many values.</summary>
        DistinctCount
    }
}
