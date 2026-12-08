namespace SolrCore.QueryBuilder
{
    /// <summary>Finds parents with a matching nested document, Solr's <c>{!parent which}</c>.</summary>
    public class ParentWhich : Query
    {
        private readonly MinusNestPath? _minusNestPath;
        private readonly PlusNestPath? _plusNestPath;
        private readonly Query? _query;

        /// <summary>Creates the query.</summary>
        /// <param name="query">Which documents count as parents. Leave it and <paramref name="minusNestPath"/> null for top-level documents.</param>
        /// <param name="minusNestPath">Leaves documents nested at this path out of the parents, for parents that are themselves nested.</param>
        /// <param name="plusNestPath">The nested documents that must match, by path and clauses.</param>
        public ParentWhich(Query? query = null, MinusNestPath? minusNestPath = null, PlusNestPath? plusNestPath = null)
        {
            _query = query;
            _minusNestPath = minusNestPath;
            _plusNestPath = plusNestPath;
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            dto.Sb.Append("{!parent which=\"");
            AllParentsFilter.Build(dto, _query, _minusNestPath);
            dto.Sb.Append("\"}");
            _plusNestPath?.Build(dto);
        }
    }
}
