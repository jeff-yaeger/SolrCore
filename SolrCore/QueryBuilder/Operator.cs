namespace SolrCore.QueryBuilder
{
    /// <summary>Joins clauses with an operator, in parentheses.</summary>
    public class Operator : Query
    {
        private readonly IBuilder[] _elements;
        private readonly string _operator;

        /// <summary>Creates the operator.</summary>
        /// <param name="operator">The text between clauses, with spaces, such as <c> AND </c>.</param>
        /// <param name="elements">The clauses.</param>
        protected Operator(string @operator, params IBuilder[] elements)
        {
            _operator = @operator;
            _elements = elements;
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            dto.Sb.Append('(');
            BuildQuery(dto);
            dto.Sb.Append(')');
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(BuildQuery, dto);
        }

        private void BuildQuery(Builder dto)
        {
            for (var i = 0; i < _elements.Length; i++)
            {
                _elements[i].Build(dto);
                if (i != _elements.Length - 1)
                {
                    dto.Sb.Append(_operator);
                }
            }
        }
    }
}