namespace SolrCore.QueryBuilder
{
    /// <summary>Whether Solr indents its JSON, the <c>indent</c> parameter. Searches send false unless they say otherwise.</summary>
    public class Indent : Query
    {
        private readonly string _indent;

        /// <summary>Creates the parameter.</summary>
        /// <param name="indent">True to indent.</param>
        public Indent(bool indent = false)
        {
            _indent = indent.ToSolrValue();
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return $"indent={_indent}";
        }
    }
}