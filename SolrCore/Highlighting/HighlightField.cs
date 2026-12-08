namespace SolrCore.Highlighting
{
    using System;

    /// <summary>A field to highlight matches in. Pass it to <see cref="QueryBuilder.HL"/>.</summary>
    public sealed class HighlightField
    {
        /// <summary>Creates the field.</summary>
        /// <param name="fieldName">The property name, or the Solr field name.</param>
        /// <param name="snippets">The most snippets to return for each document.</param>
        /// <param name="fragmentSize">About how many characters each snippet has. 0 returns the whole field.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="snippets"/> isn't positive, or <paramref name="fragmentSize"/> is negative.</exception>
        public HighlightField(string fieldName, int snippets = 1, int fragmentSize = 100)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(snippets);
            ArgumentOutOfRangeException.ThrowIfNegative(fragmentSize);
            FieldName = fieldName;
            Snippets = snippets;
            FragmentSize = fragmentSize;
        }

        /// <summary>The property name, or the Solr field name.</summary>
        public string FieldName { get; }

        /// <summary>The most snippets to return for each document.</summary>
        public int Snippets { get; }

        /// <summary>About how many characters each snippet has. 0 returns the whole field.</summary>
        public int FragmentSize { get; }
    }
}
