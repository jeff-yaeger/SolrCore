namespace SolrCore.Autocompletion
{
    /// <summary>A value of a field that completes what the user typed.</summary>
    /// <param name="Text">The value, as it was saved.</param>
    /// <param name="Count">How many of the search's matches have the value.</param>
    public sealed record Completion(string Text, long Count);
}
