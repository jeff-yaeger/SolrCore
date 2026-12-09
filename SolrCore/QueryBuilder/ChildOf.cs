namespace SolrCore.QueryBuilder
{
    /// <summary>Finds the nested documents of matching parents, Solr's <c>{!child of}</c>.</summary>
    public class ChildOf : Query
    {
        private readonly MinusNestPath? _minusNestPath;
        private readonly Query? _parents;
        private readonly PlusNestPath? _plusNestPath;
        private readonly Query? _query;

        /// <summary>Creates the query.</summary>
        /// <param name="query">Which documents count as parents. Leave it and <paramref name="minusNestPath"/> null for top-level documents.</param>
        /// <param name="minusNestPath">Leaves documents nested at this path out of the parents, for parents that are themselves nested.</param>
        /// <param name="plusNestPath">Only parents at this path.</param>
        /// <param name="parents">The parents whose nested documents to find.</param>
        public ChildOf(Query? query = null, MinusNestPath? minusNestPath = null, PlusNestPath? plusNestPath = null, Query? parents = null)
        {
            _query = query;
            _minusNestPath = minusNestPath;
            _plusNestPath = plusNestPath;
            _parents = parents;
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            dto.Sb.Append("{!child of=\"");
            AllParentsFilter.Build(dto, _query, _minusNestPath);
            dto.Sb.Append("\"}");
            BuildChosenParents(dto);
        }

        private void BuildChosenParents(Builder dto)
        {
            if (_parents != null && _plusNestPath != null)
            {
                dto.Sb.Append("(+");
                _parents.Build(dto);
                dto.Sb.Append(" +");
                _plusNestPath.Build(dto);
                dto.Sb.Append(')');
                return;
            }

            if (_parents != null)
            {
                _parents.Build(dto);
                return;
            }

            _plusNestPath?.Build(dto);
        }
    }
}
