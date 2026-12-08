namespace SolrCore.QueryBuilder
{
    /// <summary>Matches documents that match every clause: <c>(a AND b)</c>.</summary>
    public class AndOperator : Operator
    {
        /// <summary>Joins the clauses with AND.</summary>
        /// <param name="elements">The clauses.</param>
        public AndOperator(params IBuilder[] elements) : base(" AND ", elements)
        {
        }
    }
}