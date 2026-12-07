namespace SolrCoreWeb.Controllers
{
    using Microsoft.AspNetCore.Mvc;
    using Models;
    using SolrCore;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    [ApiController]
    [Route("[controller]")]
    public class OtherTestController : ControllerBase
    {
        private readonly ISolrRepository<string, OtherItem> _solrRepository;

        public OtherTestController(ISolrRepository<string, OtherItem> solrRepository)
        {
            _solrRepository = solrRepository;
        }

        [HttpPost]
        public async Task<bool> Post(OtherItem item)
        {
            var response = await _solrRepository.AddAsync(item);
            return response;
        }

        [HttpPost("Range")]
        public async Task<bool> PostRange(IEnumerable<OtherItem> items)
        {
            var response = await _solrRepository.AddRangeAsync(items);
            return response;
        }

        [HttpPut]
        public async Task<bool> Put(OtherItem item)
        {
            var update = Map(item);
            var response = await _solrRepository.UpdateAsync(update);
            return response;
        }

        [HttpPut("Range")]
        public async Task<bool> PutRange(IEnumerable<OtherItem> items)
        {
            var updates = items.Select(Map);
            var response = await _solrRepository.UpdateRangeAsync(updates);
            return response;
        }

        private static ItemUpdate Map(OtherItem item)
        {
            return new ItemUpdate
            {
                Id = item.Id,
                Name = string.IsNullOrEmpty(item.Name) ? null : new Set(item.Name),
                Type = item.Type.HasValue ? new Set(item.Type) : null,
                Price = item.Price.HasValue ? new Set(item.Price) : null
            };
        }

        [HttpDelete("{id}")]
        public async Task<bool> Delete(string id)
        {
            var response = await _solrRepository.DeleteAsync<ItemUpdate>(id);
            return response;
        }
    }
}