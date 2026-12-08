namespace SolrCore.QueryBuilder
{
    internal class CursorMark : Query
    {
        public const string Start = "*";

        private readonly string _cursorMark;

        public CursorMark(string cursorMark)
        {
            _cursorMark = cursorMark;
        }

        public override string Render(Builder dto)
        {
            return $"cursorMark={_cursorMark}";
        }
    }
}
