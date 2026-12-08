namespace SolrCore.QueryBuilder
{
    using System;
    using System.Text.RegularExpressions;

    internal static class FilterTag
    {
        private static readonly Regex AllowedTag = new Regex("^[A-Za-z0-9_.-]+$", RegexOptions.Compiled);

        // The tag goes inside Solr's {!...} syntax, so anything beyond plain names could change the query.
        public static void ThrowIfInvalid(string? tag, string parameterName)
        {
            if (tag != null && !AllowedTag.IsMatch(tag))
            {
                throw new ArgumentException($"A tag can only use letters, numbers, dots, dashes and underscores, but got \"{tag}\".", parameterName);
            }
        }
    }
}
