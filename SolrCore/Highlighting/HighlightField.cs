namespace SolrCore.Highlighting
{
    using System;

    public sealed class HighlightField
    {
        public HighlightField(string fieldName, int snippets = 1, int fragmentSize = 100)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(snippets);
            ArgumentOutOfRangeException.ThrowIfNegative(fragmentSize);
            FieldName = fieldName;
            Snippets = snippets;
            FragmentSize = fragmentSize;
        }

        public string FieldName { get; }

        public int Snippets { get; }

        public int FragmentSize { get; }
    }
}
