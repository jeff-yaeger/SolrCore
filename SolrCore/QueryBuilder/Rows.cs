namespace SolrCore.QueryBuilder
{
    using System;

    public class Rows : Query
    {
        private readonly int _rows;

        public Rows(int rows)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(rows);
            _rows = rows;
        }

        public override string Render(Builder dto)
        {
            return $"rows={_rows}";
        }
    }
}