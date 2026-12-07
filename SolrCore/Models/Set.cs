namespace SolrCore.Models
{
    public class Set : IUpdate
    {
        public Set(object? value)
        {
            Value = value;
        }

        [SolrFieldName("set")]
        public object? Value { get; }
    }
}
