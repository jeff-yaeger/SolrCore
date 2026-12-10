namespace SolrCore.Autocompletion
{
    /// <summary>What Solr's suggester thinks the user may be typing.</summary>
    /// <param name="Text">The suggested text, as it was saved. Solr doesn't escape it for HTML.</param>
    /// <param name="Weight">The weight from the suggester's weight field, higher first, or 0 without one.</param>
    /// <param name="Payload">The value of the suggester's payload field, like an id to link to, or empty without one.</param>
    public sealed record Suggestion(string Text, long Weight, string Payload);
}
