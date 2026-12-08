namespace SolrCore.QueryBuilder
{
    using System;

    public class Start : Query
    {
        private readonly int _start;

        public Start(int start = 0)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(start);
            _start = start;
        }

        public override string Render(Builder dto)
        {
            return $"start={_start}";
        }
    }
}