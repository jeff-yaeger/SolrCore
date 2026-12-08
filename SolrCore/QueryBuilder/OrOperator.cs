namespace SolrCore.QueryBuilder
{
    /// <summary>Matches documents that match any clause: <c>(a OR b)</c>.</summary>
    public class OrOperator : Operator
    {
        /// <summary>Joins the clauses with OR.</summary>
        /// <param name="elements">The clauses.</param>
        public OrOperator(params IBuilder[] elements) : base(" OR ", elements)
        {
        }
    }
}