namespace SolrCorePackageTests
{
    using System.Runtime.InteropServices;
    using Microsoft.Extensions.DependencyInjection;
    using SolrCore;
    using SolrCore.EntityDefaults;
    using SolrCore.Linq;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;
    using SolrCore.Repository;

    public static class Program
    {
        public static async Task<int> Main()
        {
            var solrUrl = Environment.GetEnvironmentVariable("SOLRCORE_SOLR_URL") ?? "http://localhost:8983/";
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri(solrUrl))
                .AddSolrRepository<string, PackageItem>(options =>
                {
                    options.CoreName = "test";
                    options.DefaultCommit = SolrCommit.Hard;
                })
                .AddEntityDefaults<PackageEntitySetter>();

            await using var provider = services.BuildServiceProvider();
            var items = provider.GetRequiredService<ISolrRepository<string, PackageItem>>();
            var runtime = RuntimeInformation.FrameworkDescription;

            try
            {
                await AddUpdateAndDeleteAsync(items);
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"FAIL on {runtime}: {exception.Message}");
                return 1;
            }

            Console.WriteLine($"PASS on {runtime} with {typeof(SolrCommit).Assembly.Location}");
            return 0;
        }

        private static async Task AddUpdateAndDeleteAsync(ISolrRepository<string, PackageItem> items)
        {
            var name = $"Package test {Guid.NewGuid():N}";
            await items.AddAsync(new PackageItem { Name = name, Price = 12.5 });

            var added = await FindByNameAsync(items, name);
            Expect(added.Count == 1, "the added item to be found");
            Expect(added[0].CreatedBy == PackageEntitySetter.UserId, "the add-on to set CreatedBy");
            Expect(added[0].Price == 12.5, "the price to round-trip");

            var foundWithLinq = await items.Where(item => item.Name == name && item.Price > 12).CountAsync();
            Expect(foundWithLinq == 1, "a LINQ query to find the added item");

            var priceFacet = await items.Where(item => item.Name == name).Where(item => item.Price > 50, tag: "price").FacetBy(item => item.Price, excludeTag: "price").Take(0).ToResponseAsync();
            Expect(priceFacet.Response.NumFound == 0 && priceFacet.GetBuckets(item => item.Price).Single().Count == 1, "a facet to count the added item while ignoring the tagged price filter");

            var nameFacet = await items.Where(item => item.Name == name).FacetBy(item => item.Name, subFacets: byName => byName.FacetBy(item => item.Price)).Take(0).ToResponseAsync();
            Expect(nameFacet.GetBuckets(item => item.Name).Single().Facets.GetBuckets("Price").Single().Count == 1, "a facet inside a facet bucket");

            var groups = await items.Where(item => item.Name == name).GroupBy(item => item.Price).ToListAsync();
            Expect(groups.Single().DocList.NumFound == 1, "grouping to put the added item in one group");

            var selectedPrice = await items.Where(item => item.Name == name).Select(item => item.Price).FirstOrDefaultAsync();
            Expect(selectedPrice == 12.5, "Select to return the price");

            var collapsed = await items.Where(item => item.Name == name).CollapseBy(item => item.Name, includeCollapsed: 1).ToResponseAsync();
            Expect(collapsed.Response.NumFound == 1 && collapsed.GetCollapsed(name).Docs.Count == 0, "a collapse to keep the only item");

            var completions = await items.Where(item => item.Name == name).AutocompleteAsync(item => item.Name, "package TEST");
            Expect(completions.Single().Text == name && completions.Single().Count == 1, "autocomplete to complete the name");

            var readWithCursor = 0;
            await foreach (var item in items.Where(item => item.Name == name).AsAsyncEnumerable())
            {
                readWithCursor++;
            }

            Expect(readWithCursor == 1, "cursor paging to read the added item");

            await items.UpdateAsync(new PackageItemPriceUpdate { Id = added[0].Id, Price = new Set(99.0) });
            var updated = await FindByNameAsync(items, name);
            Expect(updated[0].Price == 99.0, "the atomic update to change the price");

            await items.DeleteAsync<PackageItem>(added[0].Id);
            var deleted = await FindByNameAsync(items, name);
            Expect(deleted.Count == 0, "the delete to remove the item");
        }

        private static async Task<List<PackageItem>> FindByNameAsync(ISolrRepository<string, PackageItem> items, string name)
        {
            var response = await items.GetAsync(new QueryBuilder(new Q(new ByField(nameof(PackageItem.Name), name))));
            return response.Response.Docs.ToList();
        }

        private static void Expect(bool condition, string expectation)
        {
            if (!condition)
            {
                throw new InvalidOperationException($"Expected {expectation}.");
            }
        }
    }
}
