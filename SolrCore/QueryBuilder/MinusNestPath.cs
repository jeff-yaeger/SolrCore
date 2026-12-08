namespace SolrCore.QueryBuilder
{
    /// <summary>Leaves out documents nested at a path or below it: <c>-_nest_path_:/parts/*</c>.</summary>
    public class MinusNestPath : Query
    {
        private readonly NestPath _path;

        /// <summary>Creates the clause.</summary>
        /// <param name="path">The path. A copy in <see cref="NestPathStyle.Minus"/> style is used.</param>
        public MinusNestPath(NestPath path)
        {
            _path = path.CopyWithMinusStyle();
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            dto.Sb.Append("-_nest_path_:");
            _path.Build(dto);
        }
    }
}