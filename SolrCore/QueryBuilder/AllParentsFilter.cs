namespace SolrCore.QueryBuilder
{
    internal static class AllParentsFilter
    {
        private const string TopLevelDocuments = "*:* -_nest_path_:*";

        public static void Build(Builder dto, Query? query, MinusNestPath? minusNestPath)
        {
            if (query == null && minusNestPath == null)
            {
                dto.Sb.Append(TopLevelDocuments);
                return;
            }

            (query ?? new SolrCore.Query.AllQuery()).Build(dto);
            dto.Sb.Append(' ');
            minusNestPath?.Build(dto);
        }
    }
}
