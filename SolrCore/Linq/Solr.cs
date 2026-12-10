namespace SolrCore.Linq
{
    /// <summary>Solr features to use inside LINQ conditions, the way EF Core has <c>EF.Functions</c>.</summary>
    public static class Solr
    {
        /// <summary>
        /// Boosts part of a Search condition, so documents matching it score higher and come first, like
        /// <c>Solr.Boost(item.Name == "Bike", 2)</c>. In a Where it changes nothing, because filters don't affect the score.
        /// </summary>
        /// <param name="condition">The part of the condition to boost.</param>
        /// <param name="boost">How much to multiply its score by. Above 1 raises it, between 0 and 1 lowers it.</param>
        /// <returns><paramref name="condition"/> unchanged, so the same lambda still works when it runs as plain C#.</returns>
        public static bool Boost(bool condition, double boost)
        {
            return condition;
        }
    }
}
