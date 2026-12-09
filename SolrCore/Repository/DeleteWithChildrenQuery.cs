namespace SolrCore.Repository
{
    using Linq;
    using QueryBuilder;

    // Solr deletes only the documents a delete query matches, so deleting parents by query would leave their nested children behind.
    // This also matches the children of every top-level document the query matches. Solr rejects joins in delete queries, but allows a block join.
    internal sealed class DeleteWithChildrenQuery : Query
    {
        private readonly Query _query;

        public DeleteWithChildrenQuery(Query query)
        {
            _query = query;
        }

        public override string Render(Builder builder)
        {
            var matches = _query.Render(new Builder(builder.Translations));
            var topLevelMatches = $"+({matches}) +({ChildMatchQuery.TopLevelDocuments})";
            return $"({matches}) OR {{!child of=\"{ChildMatchQuery.TopLevelDocuments}\" v='{ChildMatchQuery.EscapeForSingleQuotes(topLevelMatches)}'}}";
        }
    }
}
