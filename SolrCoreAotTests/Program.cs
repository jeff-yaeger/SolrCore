namespace SolrCoreAotTests
{
    using System.Net;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using System.Text.Json;
    using Microsoft.Extensions.DependencyInjection;
    using SolrCore;
    using SolrCore.Autocompletion;
    using SolrCore.Linq;
    using SolrCore.Models;
    using SolrCore.Query;
    using SolrCore.Repository;

    // Runs SolrCore the way an app published with Native AOT does: through a JSON context, with reflection-based JSON turned off.
    public static class Program
    {
        private const string Core = "test";

        public static async Task<int> Main()
        {
            var solrUrl = Environment.GetEnvironmentVariable("SOLRCORE_SOLR_URL") ?? "http://localhost:8983/";
            var services = new ServiceCollection();
            services.AddSolrCore(options => options.BaseAddress = new Uri(solrUrl))
                .AddSolrRepository<string, AotProduct>(options =>
                {
                    options.CoreName = Core;
                    options.DefaultCommit = SolrCommit.Hard;
                })
                .UseJsonContext(AotJsonContext.Default);

            await using var provider = services.BuildServiceProvider();
            var runtime = $"{RuntimeInformation.FrameworkDescription} (dynamic code {OnOrOff(RuntimeFeature.IsDynamicCodeSupported)}, reflection-based JSON {OnOrOff(JsonSerializer.IsReflectionEnabledByDefault)})";

            try
            {
                Expect(!JsonSerializer.IsReflectionEnabledByDefault && !RuntimeFeature.IsDynamicCodeSupported, "reflection-based JSON and dynamic code to be off, as they are in a Native AOT app");
                var products = provider.GetRequiredService<ISolrRepository<string, AotProduct>>();

                // Nothing else has touched AotProduct yet, so only the repository can have run its static constructor.
                Expect(SolrEntity<AotProduct>.DefaultQueries.Count == 1, "the repository to run AotProduct's static constructor, which adds the soft delete filter");
                await RunAsync(products);
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"FAIL on {runtime}: {exception}");
                return 1;
            }

            Console.WriteLine($"PASS on {runtime}");
            return 0;
        }

        private static async Task RunAsync(ISolrRepository<string, AotProduct> products)
        {
            var run = Guid.NewGuid().ToString("N");
            var created = new DateTime(2026, 6, 1, 12, 30, 0, DateTimeKind.Utc);

            // On SolrCloud, Solr only collapses products on the same shard, and ids that start the same way go to the same shard.
            var bike = new AotProduct
            {
                Id = $"{run}!{Guid.NewGuid()}",
                Run = run,
                Name = "Bike",
                Description = "A light bike for the city",
                Price = 250,
                Color = AotColor.Red,
                Size = AotSize.Small,
                Created = created,
                Tags = ["city", "light"],
                Parts = [new AotPart { Name = "Bell", Price = 12 }]
            };
            var kettle = new AotProduct
            {
                Id = $"{run}!{Guid.NewGuid()}",
                Run = run,
                Name = "Kettle",
                Description = "A steel kettle",
                Price = 40,
                Color = AotColor.Blue,
                Size = AotSize.Large,
                Created = created,
                Parts = [new AotPart { Name = "Lid", Price = 5 }, new AotPart { Name = "Handle", Price = 8 }]
            };

            try
            {
                await products.AddRangeAsync([bike, kettle]);
                await ReadAsync(products, run, bike, kettle);
                await UpdateAndDeleteAsync(products, run, bike);
            }
            finally
            {
                await products.DeleteAsync<AotCleanup>(new ByField(nameof(AotProduct.Run), run));
            }
        }

        private static async Task ReadAsync(ISolrRepository<string, AotProduct> products, string run, AotProduct bike, AotProduct kettle)
        {
            var red = await products.Where(product => product.Run == run && product.Color == AotColor.Red).ToListAsync();
            Expect(red.Count == 1 && red[0].Id == bike.Id, "LINQ to find an enum saved by name");
            Expect(red[0].Created == bike.Created && red[0].Tags!.SequenceEqual(bike.Tags!), "a date and a list of values to round-trip");

            var large = await products.Where(product => product.Run == run && product.Size == AotSize.Large).ToListAsync();
            Expect(large.Count == 1 && large[0].Id == kettle.Id && large[0].Size == AotSize.Large, "LINQ to find an enum the JSON context saves by name");

            var colors = new[] { AotColor.Red, AotColor.Blue };
            Expect(await products.Where(product => product.Run == run && colors.Contains(product.Color)).CountAsync() == 2, "Contains to find enums saved by name");

            var withParts = await products.Where(product => product.Run == run).OrderBy(product => product.Price).IncludeChildren(product => product.Parts).ToListAsync();
            Expect(withParts.Select(product => product.Parts?.Count).SequenceEqual(new int?[] { 2, 1 }), "nested documents to be read, including a single part Solr sends as an object");

            var priciestPart = await products.Where(product => product.Id == kettle.Id).IncludeChildren(product => product.Parts!.OrderByDescending(part => part.Price).Take(1)).ToListAsync();
            Expect(priciestPart.Single().Parts!.Single().Name == "Handle", "parts sorted by Solr to be read from a subquery");

            var scored = await products.Where(product => product.Run == run).ToScoredListAsync();
            Expect(scored.Count == 2 && scored.All(document => document.Score > 0 && document.Document.Run == run), "documents to be read with their scores");

            var facets = await products.Where(product => product.Run == run).FacetBy(product => product.Color).Take(0).ToResponseAsync();
            Expect(facets.GetBuckets(product => product.Color).Select(bucket => bucket.Value).Order().SequenceEqual(["Blue", "Red"]), "a facet to count each color");

            var groups = await products.Where(product => product.Run == run).GroupBy(product => product.Color).ToListAsync();
            Expect(groups.Count == 2 && groups.All(group => group.DocList.NumFound == 1), "grouping to put each color in its own group");

            var highlighted = await products.Where(product => product.Run == run).Search(product => product.Description == "steel").Highlight(product => product.Description).ToResponseAsync();
            Expect(highlighted.GetSnippets(kettle.Id, product => product.Description).Any(snippet => snippet.Contains("<em>steel</em>")), "highlighting to mark the word searched for");
            Expect(highlighted.GetSnippets(kettle.Id, nameof(AotProduct.Description)).Count == 1, "a property name to find the field's Solr name");

            var names = await products.Where(product => product.Run == run).OrderBy(product => product.Price).Select(product => product.Name).ToListAsync();
            Expect(names.SequenceEqual(["Kettle", "Bike"]), "Select to return the names in price order");

            var collapsed = await products.Where(product => product.Run == run).CollapseBy(product => product.Run, includeCollapsed: 1).OrderBy(product => product.Price).ToResponseAsync();
            Expect(collapsed.Response.Docs.Single().Id == kettle.Id && collapsed.GetCollapsed(run).Docs.Single().Id == bike.Id, "a collapse to keep the cheapest product and return the other with it");

            var completions = await products.Where(product => product.Run == run).AutocompleteAsync(product => product.Name, "bik");
            Expect(completions.SequenceEqual([new Completion("Bike", 1)]), "autocomplete to complete the name");

            var suggestException = await CatchSolrExceptionAsync(() => products.SuggestAsync("bik"));
            Expect(suggestException?.StatusCode == HttpStatusCode.NotFound, "the suggester to be asked at the core's /suggest handler, which this core doesn't have");

            var readWithCursor = 0;
            await foreach (var _ in products.Where(product => product.Run == run).AsAsyncEnumerable(pageSize: 1))
            {
                readWithCursor++;
            }

            Expect(readWithCursor == 2, "cursor paging to read every product one page at a time");
        }

        private static async Task UpdateAndDeleteAsync(ISolrRepository<string, AotProduct> products, string run, AotProduct bike)
        {
            await products.UpdateAsync(new AotProductPriceUpdate { Id = bike.Id, Price = new Set(199.5) });
            var updated = await products.GetByIdAsync(bike.Id);
            Expect(updated.Response.Docs.Single().Price == 199.5, "an atomic update to change the price");

            await products.DeleteAsync<AotProduct>(bike.Id);
            Expect(await products.Where(product => product.Run == run).CountAsync() == 1, "the soft-deleted bike to be left out of searches");
            Expect(await products.Where(product => product.Run == run).IgnoreDefaultQueries().CountAsync() == 2, "the soft-deleted bike to still be in Solr");

            await products.Where(product => product.Run == run).DeleteAsync();
            Expect(await products.Where(product => product.Run == run).CountAsync() == 0, "a delete by query to soft delete the rest");
        }

        private static async Task<SolrException?> CatchSolrExceptionAsync(Func<Task> action)
        {
            try
            {
                await action();
                return null;
            }
            catch (SolrException exception)
            {
                return exception;
            }
        }

        private static string OnOrOff(bool isOn)
        {
            return isOn ? "on" : "off";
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
