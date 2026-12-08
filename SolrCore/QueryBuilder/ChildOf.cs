namespace SolrCore.QueryBuilder
{
    public class ChildOf : Query
    {
        private readonly MinusNestPath? _minusNestPath;
        private readonly Query? _parents;
        private readonly PlusNestPath? _plusNestPath;
        private readonly Query? _query;

        public ChildOf(Query? query = null, MinusNestPath? minusNestPath = null, PlusNestPath? plusNestPath = null, Query? parents = null)
        {
            _query = query;
            _minusNestPath = minusNestPath;
            _plusNestPath = plusNestPath;
            _parents = parents;
        }

        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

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
