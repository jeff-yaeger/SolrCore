namespace SolrCore.Connection
{
    using System.Threading;
    using System.Threading.Tasks;

    public interface ISolrConnection
    {
        Task<bool> PostAsync(string serialized, string coreName, bool commit = true, CancellationToken cancellationToken = default);
        Task<string> GetAsync(string query, string coreName, CancellationToken cancellationToken = default);
    }
}
