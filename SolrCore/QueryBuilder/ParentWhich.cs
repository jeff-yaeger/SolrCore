namespace SolrCore.QueryBuilder
{
    public class ParentWhich : Query
    {
        private readonly MinusNestPath? _minusNestPath;
        private readonly PlusNestPath? _plusNestPath;
        private readonly Query? _query;

        public ParentWhich(Query? query = null, MinusNestPath? minusNestPath = null, PlusNestPath? plusNestPath = null)
        {
            _query = query;
            _minusNestPath = minusNestPath;
            _plusNestPath = plusNestPath;
        }

        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        public override void Build(Builder dto)
        {
            dto.Sb.Append("{!parent which=\"");
            AllParentsFilter.Build(dto, _query, _minusNestPath);
            dto.Sb.Append("\"}");
            _plusNestPath?.Build(dto);
        }
    }
}
