namespace SolrCore.SpellChecking
{
    using System.Collections.Generic;

    /// <summary>A misspelled word and the words that could replace it.</summary>
    /// <param name="Word">The misspelled word as Solr read it, which is in lower case with the stock settings.</param>
    /// <param name="Alternatives">The words that could replace it, best first.</param>
    public sealed record SpellingSuggestion(string Word, IReadOnlyList<string> Alternatives);
}
