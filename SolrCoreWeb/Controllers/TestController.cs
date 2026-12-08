namespace SolrCoreWeb.Controllers
{
    using Microsoft.AspNetCore.Mvc;
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    [ApiController]
    [Route("[controller]")]
    public class TestController : ControllerBase
    {
        private readonly ISolrRepository<string, Item> _solrRepository;

        public TestController(ISolrRepository<string, Item> solrRepository)
        {
            _solrRepository = solrRepository;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var query = new QueryBuilder(
                new Q(
                    new ByRange(nameof(Item.CreatedDate),
                        DateTime.UtcNow.AddDays(-2).ToSolrValue(), DateTime.UtcNow.ToSolrValue()).And(
                        new ByField(nameof(Item.Name), "Popsicles").And(
                            new ByField(nameof(Item.Price), 5.0)).Boost(1.3).Or(
                            new ByField(nameof(Item.Name), "Bicycles").And(
                                new ByField(nameof(Item.Type), 3).Not()))
                    )
                ),
                new FL(
                    new Fields("id", nameof(Item.Name), nameof(Item.Price))
                ),
                new Sort(nameof(Item.CreatedDate), SortDirection.Desc),
                new Start(),
                new Rows(10)
            );

            var response = await _solrRepository.GetAsync(query);
            return Ok(response);
        }

        [HttpGet("Search")]
        public async Task<IActionResult> Search(string? name, double? maxPrice)
        {
            var response = await _solrRepository
                .Where(item => name == null || item.Name == name)
                .Where(item => maxPrice == null || item.Price <= maxPrice, tag: "price")
                .OrderBy(item => item.Price)
                .ThenByDescending(item => item.CreatedDate)
                .FacetBy(item => item.Type)
                .FacetByRange(item => item.Price, 0, 200, 50, excludeTag: "price")
                .Take(10)
                .ToResponseAsync();

            return Ok(new
            {
                response.Response.NumFound,
                Items = response.Response.Docs,
                Types = response.GetBuckets(item => item.Type),
                Prices = response.GetBuckets(item => item.Price)
            });
        }

        [HttpGet("Export")]
        public IAsyncEnumerable<Item> Export()
        {
            return _solrRepository.Where(item => item.Active).OrderBy(item => item.CreatedDate).AsAsyncEnumerable(pageSize: 500);
        }

        [HttpGet("GetParents")]
        public async Task<IActionResult> GetParents()
        {
            var query = new QueryBuilder(
                new Q(new ParentWhich(
                        minusNestPath: new MinusNestPath(new NestPath()),
                        plusNestPath: new PlusNestPath(
                            new NestPath(Item.Translations[nameof(Item.Child)]),
                            new ByRange<SolrChild>(nameof(SolrChild.Price), "15", "100"))
                    )
                )
                , new Rows(10)
            );

            var response = await _solrRepository.GetAsync(query, true);
            return Ok(response);
        }

        [HttpGet("GetChildren")]
        public async Task<IActionResult> GetChildren()
        {
            var query = new QueryBuilder(
                new Q(new ChildOf(parents: new ByField(nameof(Item.Active), true))),
                new FQ(new PlusNestPath(
                    new NestPath(Item.Translations[nameof(Item.Children)]),
                    new ByRange<SolrChild2>(nameof(SolrChild2.Price), 0, 30))),
                new Rows(10));

            var response = await _solrRepository.GetAsync<SolrChild2>(query, true);
            return Ok(response);
        }

        [HttpPost]
        public async Task<IActionResult> Post(Item item)
        {
            await _solrRepository.AddAsync(item);
            return NoContent();
        }

        [HttpPost("Range")]
        public async Task<IActionResult> PostRange(IEnumerable<Item> items)
        {
            await _solrRepository.AddRangeAsync(items);
            return NoContent();
        }

        [HttpPut]
        public async Task<IActionResult> Put(Item item)
        {
            var update = Map(item);
            await _solrRepository.UpdateAsync(update);
            return NoContent();
        }

        [HttpPut("Range")]
        public async Task<IActionResult> PutRange(IEnumerable<Item> items)
        {
            var updates = items.Select(Map);
            await _solrRepository.UpdateRangeAsync(updates);
            return NoContent();
        }

        private static ItemUpdate Map(Item item)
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