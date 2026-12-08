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
        public async Task<IActionResult> Post(OtherItem item)
        {
            await _solrRepository.AddAsync(item);
            return NoContent();
        }

        [HttpPost("Range")]
        public async Task<IActionResult> PostRange(IEnumerable<OtherItem> items)
        {
            await _solrRepository.AddRangeAsync(items);
            return NoContent();
        }

        [HttpPut]
        public async Task<IActionResult> Put(OtherItem item)
        {
            var update = Map(item);
            await _solrRepository.UpdateAsync(update);
            return NoContent();
        }

        [HttpPut("Range")]
        public async Task<IActionResult> PutRange(IEnumerable<OtherItem> items)
        {
            var updates = items.Select(Map);
            await _solrRepository.UpdateRangeAsync(updates);
            return NoContent();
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
        public async Task<IActionResult> Delete(string id)
        {
            await _solrRepository.DeleteAsync<ItemUpdate>(id);
            return NoContent();
        }
    }
}