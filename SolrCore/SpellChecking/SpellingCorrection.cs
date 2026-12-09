namespace SolrCore.SpellChecking
{
    /// <summary>The text the user typed with its misspelled words replaced, for a "did you mean" link.</summary>
    /// <param name="Text">The corrected text. Corrected words are in lower case with the stock settings, and the rest is kept as typed.</param>
    /// <param name="Hits">How many documents have every word of the corrected text. On SolrCloud, Solr doesn't add up the shards, so it can be lower than the real count.</param>
    public sealed record SpellingCorrection(string Text, long Hits);
}
