# SolrCore

A lightweight Apache Solr client for .NET 8, 9, 10 and 11. It talks to Solr in JSON only and plugs into the normal .NET dependency injection setup.

- NuGet: [Ebasoft.SolrCore](https://www.nuget.org/packages/Ebasoft.SolrCore)
- Optional add-on: [Ebasoft.SolrCore.EntityDefaults](https://www.nuget.org/packages/Ebasoft.SolrCore.EntityDefaults)
- Tested against Solr 9.11 and 10.1, standalone and SolrCloud

## Why SolrCore

SolrNet is the most used Solr client for .NET, and it's a solid library. I wanted something smaller that was easier to set up, so I wrote SolrCore.

- **JSON only.** Requests and responses are JSON, handled by System.Text.Json.
- **Normal .NET setup.** One AddSolrCore call, then a repository for each core that you inject where you need it.
- **Built for the features I use most.** Nested documents, atomic updates and soft deletes are built in.
- **Small.** It only depends on a few Microsoft.Extensions packages.

If you need everything Solr can do today, like facets or highlighting, SolrNet covers more. Those features are on the list for SolrCore. See "What's supported" below.

## Quick start

Start Solr with a core named items:

```
docker run -d -p 8983:8983 solr:9 solr-precreate items
```

Describe your document. SolrFieldName maps each property to a Solr field. The endings like _s and _d come from Solr's default schema, where they mean string and double.

```csharp
public class Item : SolrEntity<Item>, ISolrDocument<string>
{
    [SolrFieldName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [SolrFieldName("name_s")]
    public string? Name { get; set; }

    [SolrFieldName("price_d")]
    public double? Price { get; set; }
}
```

Register it in Program.cs:

```csharp
builder.Services.AddSolrCore(options => options.BaseAddress = new Uri("http://localhost:8983/"))
    .AddSolrRepository<string, Item>("items");
```

Then inject ISolrRepository<string, Item> and use it. These are the usings the examples need:

```csharp
using SolrCore;
using SolrCore.Facets;
using SolrCore.Grouping;
using SolrCore.Highlighting;
using SolrCore.Linq;
using SolrCore.Models;
using SolrCore.Query;
using SolrCore.QueryBuilder;
using SolrCore.Repository;
```

```csharp
await _items.AddAsync(new Item { Name = "Bike", Price = 120 });

var bikes = await _items
    .Where(item => item.Name == "Bike")
    .ToListAsync();
```

New documents show up in searches within about a second. See "Commits" if you need them sooner.

## Querying

There are two ways to write a query, and you can mix them:

- **LINQ** reads like Entity Framework and covers most everyday queries.
- **QueryBuilder** covers the rest of Solr: boosts, raw Solr syntax and nested documents.

Both escape values, so user input can't change the query.

### LINQ

```csharp
var bikes = await _items
    .Where(item => item.Price >= 50 && item.Price <= 500)
    .Where(item => item.Name == "Bike" || item.Name == "Scooter")
    .OrderByDescending(item => item.Price)
    .Skip(20)
    .Take(20)
    .ToListAsync();
```

What you can write in a lambda:

- Comparisons: `==`, `!=`, `<`, `<=`, `>` and `>=`, with the value on either side.
- Combinations: `&&`, `||` and `!`.
- Missing values: `item.Name == null`, `item.Name != null` and `item.Quantity.HasValue`.
- A bool property on its own, like `item => item.Active`.
- One of several values: `names.Contains(item.Name)`, where names is a list or array in your code.
- A field with more than one value: `item.Tags.Contains("red")`.
- A prefix: `item.Name.StartsWith("Bi")`.
- Nested documents: `item.Parts.Any(part => part.Price > 100)`, `item.Parts.All(...)` and `item.Parts.Any()`. See [Nested documents](#nested-documents).
- Variables, properties and method calls from your own code. SolrCore works out their values before sending the query.

Anything else, like `item.Name.Contains("ik")` or `item.Name.Length`, throws a NotSupportedException when you build the query, not when it runs. Write that part with QueryBuilder instead.

Filtering or searching:

- **Where** filters. Solr caches filters, and they don't change the relevance score. Each Where is sent as its own filter (fq).
- **Search** is the main query (q), and it decides the score. Use it when the order of results should depend on how well they match.
- **Solr.Boost** inside a Search makes one part count more: `.Search(item => Solr.Boost(item.Name == "Bike", 2) || item.Name == "Scooter")` puts bikes first. A boost between 0 and 1 makes a part count less. In a Where it changes nothing, because filters don't affect the score.

Running the query:

- **ToListAsync** returns the documents.
- **ToResponseAsync** returns the whole SolrResponse, including NumFound.
- **FirstOrDefaultAsync** asks Solr for one row.
- **CountAsync** and **AnyAsync** ask for no rows and read NumFound.
- **AsAsyncEnumerable** reads every match, a page at a time. See [Going through every result](#going-through-every-result).
- **ToScoredListAsync** returns each document with its score, which is how well it matched the search. Higher is better. With SearchNearest, it's how close the vector is.
- **Select** shapes the results, like `.Select(item => new { item.Name, item.Price })`. SolrCore asks Solr only for the fields the lambda reads, then runs the lambda on each document. If the lambda needs the whole document, like passing it to a method, Solr returns every field. Select works with Skip, Take, ToListAsync, FirstOrDefaultAsync and AsAsyncEnumerable.

Other things to know:

- `==` on a text field matches words, not the exact value. Solr splits text fields like `_t` and `_txt` into words, and `item.Name == "Red Bike"` finds documents with either word. To require both, write `item.Name == "Red" && item.Name == "Bike"`. On string fields like `_s`, `==` is an exact match.
- Enums are searched the way they were saved: as numbers, or by name when the property or the enum type has a `[JsonConverter]` like JsonStringEnumConverter. An enum saved by name works with `==`, `!=` and Contains, but `<` and `>` throw a NotSupportedException, because Solr would compare the names as text.
- A query object can be reused. Where, OrderBy and the rest return a new query and leave the original alone.
- OrderBy puts missing values where C# puts null: first with OrderBy, last with OrderByDescending. On its own, Solr sorts a missing number as 0 and a missing string last. To do this, SolrCore sorts on `exists(field)` first for properties that can be null, like `double?` and `string`. Properties that can't be null, like `int` and `DateTime`, sort on the value alone.
- Strings sort by character code, like `StringComparer.Ordinal`, so "Zebra" comes before "apple". C#'s own OrderBy on strings uses the current culture and would put "apple" first.
- Patterns Solr can't run, like `item.Name.Contains("ik")`, `item.Tags.Count > 1` or comparing two fields, throw a NotSupportedException when you call Where, before anything is sent.
- To include soft-deleted documents, add `.IgnoreDefaultQueries()`.
- Contains handles long lists. In testing against Solr 9, 100,000 values worked on both standalone Solr and SolrCloud.

### QueryBuilder

Use your property names in queries and SolrCore turns them into Solr field names.

```csharp
var query = new QueryBuilder(
    new Q(new ByField(nameof(Item.Name), "Bike").Or(new ByField(nameof(Item.Name), "Scooter"))),
    new FQ(new ByRange(nameof(Item.Price), 50, 500)),
    new FL(new Fields(nameof(Item.Name), nameof(Item.Price))),
    new Sort(nameof(Item.Price), SortDirection.Desc),
    new Start(0),
    new Rows(20));
```

- Q is the main query, FQ is a filter, FL picks the fields to return, and Sort, Start and Rows handle ordering and paging.
- Combine queries with And, Or, Not and Boost, or with the &, | and ! operators. `&` comes before `|` in C#, the same as AND before OR in Solr.
- ByField writes an enum by its name, like `Large`. That matches a property saved with JsonStringEnumConverter. SolrCore saves other enums as numbers, so pass the number for those: `new ByField(nameof(Item.Size), (int)Size.Large)`.
- Only Q, FQ, FL, Sort, Start, Rows and the other parameter parts go straight into QueryBuilder. A query like ByField or SameOperatorQuery placed there on its own becomes a parameter Solr ignores, and SolrCore logs a warning. Put it inside Q or FQ.

Long queries read best as named pieces joined with the operators:

```csharp
var recent = new ByRange(nameof(Item.Created), DateTime.UtcNow.AddDays(-2), DateTime.UtcNow);
var popsicles = (new ByField(nameof(Item.Name), "Popsicles") & new ByField(nameof(Item.Price), 5.0)).Boost(1.3);
var bicycles = new ByField(nameof(Item.Name), "Bicycles") & !new ByField(nameof(Item.Type), 3);

var query = new QueryBuilder(new Q(recent & (popsicles | bicycles)), new Rows(10));
```
- ByRange takes numbers, dates or Solr date math like "NOW-2DAYS". A null bound is open, so `new ByRange(nameof(Item.Price), null, 100)` means 100 or less.
- For wildcards or your own Solr syntax, use Raw. Raw is sent exactly as written and is not escaped, so never put user input in it.

```csharp
var startsWithBik = new Raw("name_s:Bik*");
```

### Mixing LINQ and QueryBuilder

Where and Search also take any QueryBuilder query, so one advanced part doesn't push the whole query back to QueryBuilder:

```csharp
var bikes = await _items
    .Where(item => item.Price >= 10)
    .Search(new Raw("name_s:Bike^2 OR name_s:Bicycle"))
    .Take(20)
    .ToListAsync();
```

Going the other way, ToQueryBuilder turns a LINQ query into a QueryBuilder you can pass to GetAsync.

### Facets

Facets count how many results have each value, like "Trek (12), Giant (8)" next to search results.

```csharp
var response = await _items
    .Where(item => item.Price <= 500)
    .FacetBy(item => item.Brand)
    .FacetByRange(item => item.Price, 0, 500, 100)
    .FacetByQuery("onSale", item => item.OnSale)
    .Take(20)
    .ToResponseAsync();

var brands = response.GetBuckets(item => item.Brand);
var priceRanges = response.GetBuckets(item => item.Price);
var onSaleCount = response.Facets.GetCount("onSale");
```

- **FacetBy** counts each value of a field, most common first. It returns the top 10. Pass a limit for more, or `TermsFacet.AllValues` for all of them.
- **FacetByRange** counts values in equal ranges. For dates, the gap is Solr date math like "+1MONTH" or "+7DAYS".
- **FacetByQuery** counts the results that match a lambda. Read it back by the name you gave it.
- Each bucket has a Value and a Count. Values come back as text, the way Solr sends them: "Trek", "100.0" or "2026-01-01T00:00:00Z".
- Facets count every match, not just the page that came back. Use `.Take(0)` when you only need the counts.
- When nothing matches, Solr sends no buckets, so GetBuckets returns an empty list, even for FacetByRange.
- FacetBy and FacetByRange are named after the property, so `response.Facets.GetBuckets(nameof(Item.Brand))` reads the same facet as `response.GetBuckets(item => item.Brand)`.
- Each facet needs its own name. To put FacetBy and FacetByRange on one field, name one yourself with `.Facet(new TermsFacet("brandCounts", nameof(Item.Brand)))`.
- With QueryBuilder, add `new JsonFacet(new TermsFacet("brands", nameof(Item.Brand)))` and read `response.Facets.GetBuckets("brands")`.
- On SolrCloud, SolrCore asks each shard to recheck the top values, so their counts include every shard.

#### Facets inside facets

A facet can have its own facets, counted separately inside each bucket, like the price ranges for each brand:

```csharp
var response = await _items
    .FacetBy(item => item.Brand, subFacets: brand => brand
        .FacetByRange(item => item.Price, 0, 500, 100)
        .FacetByQuery("onSale", item => item.OnSale))
    .Take(0)
    .ToResponseAsync();

foreach (var brand in response.GetBuckets(item => item.Brand))
{
    var priceRanges = brand.Facets.GetBuckets(nameof(Item.Price));
    var onSaleCount = brand.Facets.GetCount("onSale");
}
```

- Every facet type takes subFacets, and they can go more than one level deep.
- A bucket without nested facets has empty Facets.
- A FacetByQuery with subFacets has its results in `response.Facets.GetFacets("onSale")`. GetCount still returns its count.
- Two buckets are equal when they have the same value, count and nested facets.
- With QueryBuilder, set SubFacets: `new TermsFacet("brands", nameof(Item.Brand)) { SubFacets = new[] { new RangeFacet(...) } }`.

#### Stats

FacetStat works out a single number over the matches, like the price range for a slider or the average price for each brand:

```csharp
var response = await _items
    .Where(item => item.Price >= minimum && item.Price <= maximum, tag: "price")
    .FacetStat(item => item.Price, FacetStatistic.Minimum, excludeTag: "price")
    .FacetStat(item => item.Price, FacetStatistic.Maximum, excludeTag: "price")
    .FacetBy(item => item.Brand, subFacets: brand => brand.FacetStat(item => item.Price, FacetStatistic.Average))
    .Take(20)
    .ToResponseAsync();

var lowestPrice = response.GetStat(item => item.Price, FacetStatistic.Minimum);
var averagePerBrand = response.GetBuckets(item => item.Brand).Select(brand => brand.Facets.GetStat("AveragePrice"));
```

- The statistics are Minimum, Maximum, Average, Sum and DistinctCount.
- A stat is named after what it works out, like AveragePrice. Pass a name for a different one, which you need for two of the same stat on one field.
- GetStat works like C# when no matching document has a value: Minimum, Maximum and Average return null, and Sum and DistinctCount return 0. When nothing matches at all, every stat returns null. For dates, use `response.Facets.GetStatText(name)`, which returns the date as Solr writes it.
- On SolrCloud, DistinctCount is exact for small numbers of values but becomes an estimate when a shard has many, the way Solr's unique() works.
- With QueryBuilder, add `new StatFacet("lowestPrice", FacetStatistic.Minimum, nameof(Item.Price))` to a JsonFacet or to SubFacets.

#### Keeping the other choices visible

When a user picks Trek, a normal facet only counts what's left, so every other brand drops to zero. To keep showing "Giant (8)" next to the selected Trek, tag the brand filter and tell the brand facet to ignore it:

```csharp
var response = await _items
    .Where(item => item.Price <= 500)
    .Where(item => selectedBrands.Contains(item.Brand), tag: "brand")
    .FacetBy(item => item.Brand, excludeTag: "brand")
    .FacetByRange(item => item.Price, 0, 500, 100)
    .ToResponseAsync();
```

- The results still only include the selected brands.
- The brand counts act as if no brand were picked, but they still respect every other filter, like the price limit and soft deletes.
- The price ranges don't ignore anything, so they count only the selected brands.
- Every facet type takes excludeTag. With QueryBuilder, use `new TaggedFQ("brand", query)` for the filter and `new TermsFacet(...) { ExcludeTag = "brand" }` for the facet.
- Tags can only use letters, numbers, dots, dashes and underscores.

### Grouping

Grouping returns the best few results for each value of a field, like the 3 cheapest bikes from each brand.

```csharp
var brands = await _items
    .Where(item => item.Price <= 500)
    .OrderBy(item => item.Price)
    .GroupBy(item => item.Brand, perGroup: 3)
    .Take(10)
    .ToListAsync();

foreach (var brand in brands)
{
    // brand.Value is "Trek", brand.DocList.NumFound is how many Trek items matched, brand.DocList.Docs holds the 3 cheapest.
}
```

- perGroup sets how many documents each group returns, and defaults to 1.
- After GroupBy, Skip and Take count groups, not documents.
- OrderBy sorts the documents inside each group, and sorts the groups by their first document.
- Value is text, the way Solr sends it: "Trek" or "20.0". Documents without the field share one group whose Value is null.
- CountAsync returns the number of groups.
- Group by a field with one value per document. Grouping by a field like `_ss` throws a SolrException, because Solr can't group by fields with more than one value.
- **On SolrCloud, the group count can be too high** unless every document with the same value is on the same shard. Each shard counts its own groups, so a value on two shards is counted twice. In testing, 20 documents with 2 prices on 2 shards reported 4 groups.
  - To keep each value on one shard, start the id with the value and a `!`, like `Trek!` followed by a Guid. SolrCloud's default router puts ids with the same prefix on the same shard.
  - The groups themselves are complete on SolrCloud. Each group has the right documents and NumFound, wherever its documents are.
- With QueryBuilder, add `new Group(nameof(Item.Brand), limit: 3)` and read `response.GetGroups(nameof(Item.Brand))`.

### Collapsing

Collapsing keeps one result for each value of a field, like one result per product when each size is its own document. The results are still a plain list, so Skip, Take, CountAsync, facets and AsAsyncEnumerable work as usual. Grouping returns groups instead.

```csharp
var items = await _items
    .Where(item => item.Price <= 500)
    .CollapseBy(item => item.ProductCode)
    .OrderBy(item => item.Price)
    .Take(20)
    .ToListAsync();
```

- The kept document is the first one in the query's order, here the cheapest of each ProductCode. Without OrderBy, it's the most relevant. Ties go to the lowest id, so the same document is kept each time.
- Documents without a value are each kept, as if each had a value of its own. Pass `CollapseMissing.KeepOne` to keep one of them, or `CollapseMissing.LeaveOut` to leave them out, which is what Solr does on its own.
- CountAsync, Skip and Take, facets and AutocompleteAsync only count the kept documents.
- Collapse by a string, int or float property with one value. Solr throws a SolrException for other types, like long, double, bool, date or text, and for lists.
- DeleteAsync throws an InvalidOperationException after CollapseBy, because Solr would delete every match, not only the kept ones. GroupBy throws one too, because Solr rejects a search that both collapses and groups.

To get the collapsed documents too, pass includeCollapsed:

```csharp
var response = await _items
    .CollapseBy(item => item.ProductCode, includeCollapsed: 5)
    .OrderBy(item => item.Price)
    .ToResponseAsync();

foreach (var item in response.Response.Docs)
{
    var otherSizes = response.GetCollapsed(item.ProductCode);

    // otherSizes.NumFound is how many were collapsed into item, and otherSizes.Docs holds up to 5 of them, in the same order.
}
```

- GetCollapsed takes the value as Solr writes it. For an int, pass `item.Size.ToString(CultureInfo.InvariantCulture)`. Solr writes a whole float with a decimal place, like "2.0".
- With KeepOne, `GetCollapsed(null)` returns the documents without a value that weren't kept.
- AsAsyncEnumerable collapses, but doesn't return the collapsed documents.
- **On SolrCloud, Solr only collapses documents on the same shard.** A value on two shards is kept once on each. Start the id with the value and a `!`, like `B-100!` followed by a Guid, so documents with the same value go to the same shard.
- With QueryBuilder, add `new Collapse(nameof(Item.ProductCode), new[] { new Sort(nameof(Item.Price)) }, includeCollapsed: 5)`. The sorts in Collapse pick the kept document, so add the same Sort to the QueryBuilder to sort the results that way too.

### Vector search

Vector search finds the documents whose embeddings are closest to yours, for "more like this" or searching by meaning. Your app creates the embeddings, for example with an embedding model, and SolrCore stores and searches them.

Solr's default schema has no vector field, so add one first. The vector size has to match your embedding model:

```json
{"add-field-type": {"name": "knn_vector_768", "class": "solr.DenseVectorField", "vectorDimension": 768, "similarityFunction": "cosine"}}
{"add-field": {"name": "embedding_v768", "type": "knn_vector_768", "indexed": true, "stored": true}}
```

Store the embedding as a float array, then search with SearchNearest:

```csharp
[SolrFieldName("embedding_v768")]
public float[]? Embedding { get; set; }
```

```csharp
var similar = await _items
    .Where(item => item.Active)
    .SearchNearest(item => item.Embedding, queryEmbedding, topK: 10)
    .Take(10)
    .ToListAsync();
```

- Results come back closest first.
- Solr's vector index is approximate, so now and then it misses a close document and returns the next one instead. In testing with 54 vectors, 1 of 60 searches on standalone Solr 9 missed one of its top 4.
- Where filters are applied before the nearest documents are picked, so you still get up to topK results that pass the filters.
- A vector with the wrong number of values throws a SolrException with Solr's message about the dimension.
- **On SolrCloud, each shard returns its own topK**, so you can get up to topK × shards results. In testing, topK 1 on 2 shards returned 2. Add `.Take(topK)` to get exactly topK.
- With QueryBuilder, use `new Knn(nameof(Item.Embedding), queryEmbedding, topK: 10)` as the main query.

### More like this

SearchSimilar finds the documents that share the most words with one document, for "similar products" on a product page. It works on the text you already store, so you don't need embeddings or a schema change.

```csharp
var similar = await _items
    .Where(item => item.Active)
    .SearchSimilar(id, item => item.Name, item => item.Description)
    .Take(5)
    .ToListAsync();
```

- The best matches come first, and the document you passed isn't in the results.
- **On SolrCloud, the order is less reliable.** Each shard scores its documents with its own word counts, so a good match on one shard can rank below a weaker one on another. In testing, the closest match came first in only about half of the runs. Which documents come back doesn't change.
- Where filters and soft deletes still apply.
- Pass one or more text properties to compare.
- An id that no document has throws a SolrException.
- SearchSimilar uses every word, even one that appears once. Solr's own defaults skip words that appear less than twice in the document or in fewer than 5 documents, which usually finds nothing in short text. To change them, use the MoreLikeThis query: `.Search(new MoreLikeThis(id, new[] { nameof(Item.Description) }, minimumTermFrequency: 2, minimumDocumentFrequency: 5))`.
- With QueryBuilder, use the same MoreLikeThis query as the main query.

### Highlighting

Highlighting returns short snippets of the text with the search words marked, for showing under each result.

```csharp
var response = await _items
    .Search(item => item.Description == searchText)
    .Highlight(item => item.Description)
    .ToResponseAsync();

foreach (var item in response.Response.Docs)
{
    var snippets = response.GetSnippets(item.Id, result => result.Description);
}
```

- Snippets are HTML. Solr escapes the document's own text, so a stored `<script>` comes back as `&lt;script&gt;`, and only the `<em>` tags around matches are real HTML. Style `em` with CSS to change how matches look.
- Only Search is highlighted. Where filters don't mark anything, because Solr only highlights the main query.
- Each field is only highlighted for what the search matched in that field.
- Highlight works best on text fields like `_t` and `_txt_en`, which Solr splits into words.
- Each Highlight call adds a field. snippets sets the most snippets per field, which defaults to 1. Matches close together share one snippet. fragmentSize sets about how many characters a snippet has, which defaults to 100.
- A document with no match in a field returns no snippets, so you can fall back to the start of the text.
- With QueryBuilder, add `new HL(new HighlightField(nameof(Item.Description)))` and read `response.GetSnippets(id, nameof(Item.Description))`.

### Spell checking

Spell checking suggests corrections for what the user typed, for a "Did you mean bike helmet?" link. It needs a one-time change to Solr's config, shown below.

```csharp
var response = await _items
    .Search(item => item.Description == searchText)
    .SpellCheck(searchText, item => item.Description)
    .ToResponseAsync();

if (response.Response.NumFound == 0 && response.SpellCheck.Corrections.Count > 0)
{
    var didYouMean = response.SpellCheck.Corrections[0].Text;
}
```

- Corrections are the whole text with the misspelled words replaced, like "bike helmet" for "bkie helmt". Solr only returns a correction when a document has every word of it in the properties you pass, with your Where filters and soft deletes applied. Hits says how many documents that is.
- Suggestions lists each misspelled word with the words that could replace it, best first. It's filled in even when there's no correction, for example when the text has a word no document has.
- Solr compares the text with the words in one field of the index, which you pick in the setup. A word found there counts as spelled correctly. With the stock settings, Solr only suggests words that start with the same letter and are at most two letters off, and it skips words shorter than 4 letters.
- Corrected words come back in lower case, and the rest of the text is kept as typed.
- The text is read as plain words, the same as a search. A minus, quotes, AND, OR, NOT or field:value in it have no special meaning, so a user can't use them to search fields you didn't pass.
- Solr checks each correction with a small extra search. It tries up to 10, or more if you ask for more than 10 corrections.
- On SolrCloud, Hits can be lower than the real count, because Solr doesn't add up the shards. In testing with two shards, it was the count from the shard with the most matches.
- Empty text checks nothing.
- To get more corrections or suggestions, pass a SpellCheck instead: `.SpellCheck(new SpellCheck(searchText, new[] { nameof(Item.Description) }, corrections: 3, suggestionsPerWord: 10))`. With QueryBuilder, add the same SpellCheck and read `response.SpellCheck`.

**Setting up Solr.** Solr's /select handler doesn't run spell checking until you add it, and the stock spell checker reads the `_text_` field, which is empty unless you fill it. One request to Solr's config API fixes both. Set field to the text field with your words:

```bash
curl http://localhost:8983/solr/items/config -H "Content-Type: application/json" -d '{
  "update-searchcomponent": {
    "name": "spellcheck",
    "class": "solr.SpellCheckComponent",
    "queryAnalyzerFieldType": "text_general",
    "spellchecker": {
      "name": "default",
      "field": "description_t",
      "classname": "solr.DirectSolrSpellChecker",
      "distanceMeasure": "internal",
      "accuracy": 0.5,
      "maxEdits": 2,
      "minPrefix": 1,
      "maxInspections": 5,
      "minQueryLength": 4,
      "maxQueryFrequency": 0.01
    }
  },
  "update-requesthandler": {
    "name": "/select",
    "class": "solr.SearchHandler",
    "defaults": { "echoParams": "explicit", "rows": 10 },
    "last-components": ["spellcheck"]
  }
}'
```

- This replaces the /select handler's settings. The defaults shown are the stock ones. If your /select has other settings, add them.
- On SolrCloud, send it to the collection. It changes the collection's configset, so other collections that share the configset get it too.
- To check words from several fields, copy them into one text field with the schema API's add-copy-field, and set field to that.
- If your configset has no spellcheck component, use add-searchcomponent instead of update-searchcomponent.
- Without the setup, Solr leaves spell checking out of its response without an error. SpellCheck is then empty, and SolrCore logs a warning.

### Autocomplete

SolrCore has two ways to fill a search box's dropdown as the user types. AutocompleteAsync completes from the values of a property, through a normal search. SuggestAsync asks Solr's suggester, which needs some setup.

```csharp
var completions = await _items
    .Where(item => item.Category == "Bikes")
    .AutocompleteAsync(item => item.Name, text, count: 8);

// For "bik": "Bike Helmet", "Bike Lock", "Mountain Bike". completions[0].Count is how many items are named "Bike Helmet".
```

- Values that start with the text come first, then values with a later word that starts with it. Each part lists the most common values first. Pass `anyWord: false` to only get values that start with the text.
- A word starts after anything that isn't a letter or a digit, like a space, a hyphen or a bracket. "bik" finds "E-Bike Charger" but not "Motorbike".
- Case is ignored, in any language. The text is matched as plain characters, so a `.`, `*` or `(` in it has no special meaning. Spaces before it are ignored.
- Only the search's matches count, so Where, Search, CollapseBy and soft deletes apply.
- Use a string property, or a list of strings, which completes each value in the list. With Solr's stock schema, a text property returns nothing, because Solr can't count its words. A number or date property throws a SolrException.
- Empty text returns an empty list without asking Solr.
- Solr checks each different value of the property among the matches, so it gets slower as the number of different values grows. For a field with millions of them, use the suggester.
- With QueryBuilder, add `new Autocomplete(nameof(Item.Name), text, count: 8)` and read `response.Completions`. Each of the two parts has up to count values.

**Solr's suggester.** SuggestAsync matches the words of the text anywhere in the value, ranks by a weight field like popularity, and can return a value like the id with each suggestion. It reads every document in the core, so Where filters don't apply to it.

```csharp
var suggestions = await _items.SuggestAsync(text, count: 8, contextFilter: "true");

// For "bik": "Mountain Bike", "Bike Helmet". suggestions[0].Weight is its popularity, and Payload is its id.
```

- Every word of the text has to be in the value, and the last one can be the start of a word. "helmet bi" finds "Bike Helmet". Highest weight comes first.
- The text is read as words. Symbols around them are ignored, and AND, OR or a colon have no special meaning. Text without a letter, digit or emoji returns an empty list without asking Solr, because the suggester would return its top suggestions for it.
- Solr returns a suggestion for each document. SolrCore returns suggestions with the same text and payload once, and asks Solr for more so the list still fills up. With the id as the payload, products with the same name each come back.
- The suggester doesn't see new or changed documents until it's built again. Call `BuildSuggesterAsync()` after writes or on a timer. It reads the whole core on every shard, so it can take a while on a large core.
- On a large core the build can take longer than the server's Timeout. BuildSuggesterAsync then throws, but Solr finishes the build, and suggestions come from the previous build until it does.
- Asking before the first build throws a SolrException that says to call BuildSuggesterAsync. A core without the /suggest handler throws one with status 404.
- Soft-deleted documents are suggested too, unless the suggester's context field holds the soft delete field and you pass `contextFilter: "true"`. The setup below does that.
- The text comes back as it was saved, not escaped for HTML.
- To ask a suggester other than the one named default, pass its name: `SuggestAsync(text, dictionary: "brands")` and `BuildSuggesterAsync("brands")`.

**Setting up Solr.** Add a /suggest handler with one request to Solr's config API. Set field to the property to suggest, weightField to a number like popularity, and payloadField to what you want back with each suggestion:

```bash
curl http://localhost:8983/solr/items/config -H "Content-Type: application/json" -d '{
  "add-searchcomponent": {
    "name": "suggest",
    "class": "solr.SuggestComponent",
    "suggester": {
      "name": "default",
      "lookupImpl": "AnalyzingInfixLookupFactory",
      "dictionaryImpl": "DocumentDictionaryFactory",
      "field": "name_s",
      "weightField": "popularity_i",
      "payloadField": "id",
      "contextField": "active_s",
      "suggestAnalyzerFieldType": "text_general",
      "highlight": "false",
      "buildOnCommit": "false",
      "buildOnStartup": "false"
    }
  },
  "add-requesthandler": {
    "name": "/suggest",
    "class": "solr.SearchHandler",
    "startup": "lazy",
    "defaults": { "suggest": "true", "suggest.count": 10 },
    "components": ["suggest"]
  }
}'
```

The context field has to be a string field, so copy the soft delete field into one with the schema API:

```bash
curl http://localhost:8983/solr/items/schema -H "Content-Type: application/json" -d '{
  "add-copy-field": { "source": "active_b", "dest": "active_s" }
}'
```

- Write the documents again after adding the copy field, so they have active_s, then call BuildSuggesterAsync.
- Settings values have to be text, like `"false"`. Solr rejects true and false without quotes.
- On SolrCloud, send both to the collection. They change the collection's configset, so other collections that share it get them too.
- buildOnCommit `"true"` builds the suggester on every commit, which saves calling BuildSuggesterAsync but slows down commits on a large core.
- SolrCore asks the /suggest handler rather than /select, because on SolrCloud the suggest component in /select returns each suggestion once for every shard.

### How many results come back

A query without Rows returns 10 results, the same as Solr's own default. NumFound still tells you how many matched in total. If 10 is too few for your app, change the default once instead of adding Rows to every query:

- **For a whole server:** set DefaultRows next to BaseAddress in appsettings.json.

  ```json
  "Solr": {
    "BaseAddress": "http://localhost:8983/",
    "DefaultRows": 100
  }
  ```

- **For one core:** set DefaultRows on its repository. It wins over the server's setting.

  ```csharp
  .AddSolrRepository<string, Item>(options =>
  {
      options.CoreName = "items";
      options.DefaultRows = 50;
  })
  ```

- **For one query:** add `.Take(...)` in LINQ or `new Rows(...)` in QueryBuilder. It always wins.

Deletes don't depend on this setting. When SolrCore looks up which documents to soft delete, it pages through every match.

### Paging deep into results

Start and Rows are fine for the first few hundred pages. A Start past the last result returns no documents, and NumFound still tells you how many matched.

Be careful with very large Start values:

- Solr has to collect start + rows results to return one page, so each page gets slower and uses more memory the deeper you go.
- On SolrCloud, one query with a huge Start can crash Solr. In testing, start=1,000,000,000 crashed a SolrCloud node with a 512 MB heap, even though only 20,000 documents existed. Standalone Solr handled the same query fine.
- On SolrCloud, start + rows must also be less than 2,147,483,647, or Solr rejects the query.

If users can pick any page number, set a maximum page in your app. To go through every result, use AsAsyncEnumerable instead.

### Going through every result

To read every match, like for an export or a cleanup job, use AsAsyncEnumerable. It uses Solr's cursor paging, so the thousandth page is as fast as the first.

```csharp
await foreach (var item in _items.Where(item => item.Active).OrderBy(item => item.Created).AsAsyncEnumerable())
{
    await ExportAsync(item);
}
```

- It asks Solr for 1,000 documents at a time. Pass pageSize to change that.
- Take limits the total. Skip throws an InvalidOperationException, because a cursor always starts at the first result.
- SolrCore adds the id to the end of the sort. A cursor picks up after the last document's sort values, and without the id, documents with the same values could be skipped or repeated. Solr rejects cursor queries without it.
- Without OrderBy, results come back in relevance order.
- A document that changes while the loop runs can be missed or show up twice, if the change moves it in the sort order. For jobs that also update what they read, sort by something that doesn't change, like the id.

### Empty and missing values

- An empty string searches for an empty value. Solr's default schema drops blank values when it saves a document, so with that schema an empty string usually matches nothing. Atomic updates are the exception: a Set or Add with an empty string keeps it, and a search for an empty string then finds it.
- A null value throws an ArgumentNullException before anything is sent to Solr. To find documents where a field is missing, use `new Raw("-name_s:*")`.

### Dates

- SolrCore sends every date to Solr in UTC.
- A DateTime with Kind Local is converted to UTC first.
- A DateTime with Kind Unspecified is treated as if it were already UTC, so 12:00 is stored as 12:00 UTC. If yours are in local time, set the Kind, or convert them before you save.
- Dates read back from Solr always have Kind Utc.
- Solr keeps dates to the millisecond, so anything smaller is lost.
- Store a DateOnly in a date field, like `*_dt`. It's saved and searched as midnight UTC.

### Numbers

- Solr has no decimal type. A decimal in a double field comes back with about 16 significant digits.
- Solr's long fields hold up to long.MaxValue. A larger ulong is changed to long.MaxValue without an error.
- NaN and infinity can be saved and read back. A range like `item.Price > 0` doesn't match NaN, and matches infinity. Solr sorts NaN after infinity, where C# sorts it first.

### Fields with more than one value

If a Solr field holds more than one value, its property needs to be a list, like `List<string>`. If the property is a single string, reading the document throws a JsonException that names the field.

This usually means the field's type in Solr isn't what you expected. When Solr's default schema sees a field name it doesn't know, it guesses the type, and it guesses that the field can hold several values. To avoid that:

- Use a field name ending that says what you want. `name_s` is one string and `tags_ss` is a list of strings. The same goes for `_i` and `_is`, `_d` and `_ds`, and `_dt` and `_dts`.
- Or define the field in your Solr schema before you add any documents.

## Updating

Atomic updates change single fields and leave the rest of the document alone. Make a class with IUpdate properties for the fields you want to change. Fields left null aren't sent.

```csharp
public class ItemUpdate
{
    [SolrFieldName("id")]
    public string Id { get; set; } = string.Empty;

    [SolrFieldName("name_s")]
    public IUpdate? Name { get; set; }

    [SolrFieldName("price_d")]
    public IUpdate? Price { get; set; }
}

await _items.UpdateAsync(new ItemUpdate { Id = id, Price = new Set(99.0) });
```

The updates are Set, Add, AddDistinct, Remove and Increment.

Solr 8, 9 and 10 can fail with a 500 error when an Increment or Remove changes a field that an earlier update emptied, with a Set to null or a Remove of its last value, and nothing was committed in between. This is a bug in Solr. To avoid it, send the update that empties the field with `SolrCommit.Soft`.

## Deleting and soft deletes

DeleteAsync<Item>(id) removes the document from Solr, along with any nested documents under it.

To delete everything that matches a condition, use LINQ:

```csharp
await _items.Where(item => item.Created < cutoff).DeleteAsync();
```

- It deletes every match, the same way as `DeleteAsync<Item>(query)`. Types with soft delete are marked inactive. Other types are removed from Solr, along with their nested documents.
- It needs a Where or Search. To delete every document, use DeleteAllAsync, so nobody does it by accident.
- Skip and Take throw an InvalidOperationException, because Solr deletes every match and can't stop after some of them.

If you'd rather keep deleted documents around, use a soft delete. Add ISolrSoftDelete and an Active field, and call SetStandardDefaults in a static constructor so searches only return active documents.

```csharp
public class Product : SolrEntity<Product>, ISolrDocument<string>, ISolrSoftDelete
{
    static Product()
    {
        SetStandardDefaults();
    }

    [SolrFieldName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [SolrFieldName("active_b")]
    public bool Active { get; set; }
}
```

- Adding a product sets Active to true.
- Deleting a product only sets Active to false. The rest of the document is kept.
- To search everything, including deleted products, add `.IgnoreDefaultQueries()` in LINQ, or pass ignoreDefaultQueries: true to GetAsync.
- The active check is sent to Solr as a filter, separate from your query, so it works with any query you write, including nested ones.

If deleting needs to change more than Active, like who deleted it and when, make an update class that implements ISolrDeleteAsUpdate and fill it in with a write interceptor. The EntityDefaults add-on does this for you.

## Commits

By default, writes ask Solr to commit within one second. That's cheap, and Solr batches commits together. You can change it on a single call or for a whole repository:

```csharp
await _items.AddAsync(item, SolrCommit.Soft);

builder.Services.AddSolrCore(options => options.BaseAddress = new Uri("http://localhost:8983/"))
    .AddSolrRepository<string, Item>(options =>
    {
        options.CoreName = "items";
        options.DefaultCommit = SolrCommit.Soft;
    });
```

The choices are None, Soft, Hard and Within(time). Soft makes a document searchable right away. Hard also writes it to disk, which is slower.

## Errors

If Solr rejects a request, SolrCore throws a SolrException. It has the status code, the request path and Solr's own error message, so you can see what went wrong without digging through Solr's logs.

```csharp
catch (SolrException exception)
{
    _logger.LogWarning("Solr said {StatusCode}: {Message}", exception.StatusCode, exception.SolrMessage);
}
```

Timeouts and cancellation work the way they do everywhere else in .NET:

- If Solr doesn't answer within the server's Timeout (100 seconds by default), you get a TaskCanceledException with a TimeoutException inside it.
- If you cancel the CancellationToken, you get an OperationCanceledException and SolrCore stops waiting right away. If the token is already cancelled, nothing is sent.

When something other than Solr answers:

- If a proxy or load balancer returns an HTML error page, the SolrException has the page's title or text, like "502 Bad Gateway", not the raw HTML.
- If the response is 200 OK but isn't JSON, like a login page, you get a SolrException that says the response wasn't JSON.

When Solr can't be reached, for example while it restarts, you get an HttpRequestException. You don't need to reset anything. The next request reconnects on its own once Solr is back.

If you add automatic retries, keep in mind that SolrCore sends updates and queries as POST requests, so a retry policy will retry both. Searches and adds are safe to send twice. Atomic updates like Increment, Add and Remove aren't, because Solr would apply them twice.

## Nested documents

A property that holds another document, or a list of them, is saved as nested documents in Solr. For example, give Item a list of parts:

```csharp
[SolrFieldName("parts")]
public List<Part>? Parts { get; set; }
```

**Finding parents by their children.** With LINQ, use Any or All on the list:

```csharp
var withExpensiveParts = await _items.Where(item => item.Active && item.Parts.Any(part => part.Price >= 100)).ToListAsync();
var allPartsCheap = await _items.Where(item => item.Parts.All(part => part.Price < 20)).ToListAsync();
```

- Any and All work next to other conditions, inside `||` and behind `!`.
- In a Search, Any scores the item by its best matching part, so `Solr.Boost` works around it too.
- `item.Parts != null` means the item has at least one part, and `item.Parts == null` means it has none. Solr doesn't keep empty lists, so an item saved with an empty list has no parts.
- All is true for items without parts, the same as in C#.
- One level only. Any inside Any, or a part condition that reads the item, like `part.Price > item.Price`, throws a NotSupportedException.

With QueryBuilder, ParentWhich finds items with a part that costs 100 or more:

```csharp
var parentsWithExpensiveParts = new QueryBuilder(
    new Q(new ParentWhich(
        plusNestPath: new PlusNestPath(
            new NestPath(Item.Translations[nameof(Item.Parts)]),
            new ByRange<Part>(nameof(Part.Price), 100, null)))));

var response = await _items.GetAsync(parentsWithExpensiveParts);
```

**Getting the children back.** Solr leaves nested documents out of results unless you ask for them. With LINQ, use IncludeChildren:

```csharp
var items = await _items
    .Where(item => item.Active)
    .IncludeChildren(item => item.Parts, part => part.Price < 20, limit: 5)
    .ToListAsync();
```

- Leave out the filter to get every part, and the limit to get them all.
- Parts come back in the order they were saved, unless you sort them.
- Call it once for each nested property you want. It works with ToScoredListAsync, AsAsyncEnumerable, GroupBy, and a Select that reads the parts.
- An item with no matching parts has Parts set to null.
- One level only: the parts' own nested documents aren't returned.

**Sorting the children.** Write Where, OrderBy, OrderByDescending, ThenBy, ThenByDescending, Skip and Take on the property, the way EF Core's Include works:

```csharp
var items = await _items
    .Where(item => item.Active)
    .IncludeChildren(item => item.Parts.Where(part => part.Price < 20).OrderByDescending(part => part.Price).Take(5))
    .ToListAsync();
```

- Missing values sort the way C# sorts null, and parts that tie stay in the order they were saved, like LINQ's OrderBy.
- Put Where and the sort first, then Skip, then Take. Anything else throws NotSupportedException, because Solr can't run it in that order.
- A sort or Skip returns at most 10,000 parts for each item unless Take asks for more. Solr's [child] transformer can't sort, so SolrCore uses [subquery], which runs a small search for each item. On SolrCloud, Solr reserves memory for every part a subquery could return, and asking for millions crashes it, so keep Take to what you need.
- Without a sort or Skip, SolrCore still uses [child], so there's no ceiling: Where and Take work like the filter and limit.
- If Parts is nullable, write `item.Parts!.OrderBy(...)` to quiet the compiler. SolrCore never runs the lambda, so the `!` is safe.
- Sorted parts need the default serializer, which reads Solr's subquery results. A serializer of your own has to read `{ "numFound": 3, "docs": [...] }` into the list.

With QueryBuilder, give Child the property name and put it in FL. ChildFilter, Sort, Start and Limit inside it work like LINQ's Where, OrderBy, Skip and Take:

```csharp
var withCheapestParts = new QueryBuilder(
    new Q(new ByField(nameof(Item.Active), true)),
    new FL(
        new Fields(nameof(Item.Name), nameof(Item.Price)),
        new Child(
            nameof(Item.Parts),
            new ChildFilter(new ByRange<Part>(nameof(Part.Price), null, 20)),
            new Sort<Part>(nameof(Part.Price)),
            new Limit(5))));
```

- Use Sort<Part>, so the part's property names turn into its Solr field names. Several Sorts sort the way OrderBy and ThenBy do.
- It returns the same parts in the same order as IncludeChildren, including where missing values go and the 10,000 ceiling.
- A parent field list, like the Fields above, also makes SolrCore use [subquery], even without a sort. Solr's [child] transformer drops the children unless the parent's field list names the property, and then gives them only the parent's fields.
- With [subquery], SolrCore adds id to the parent's fields, because Solr finds the parts by the parent's id.
- A Child without a property name works as before: it returns every nested property, and Solr ignores a Sort inside it.

**Finding the children of a parent.** ChildOf returns the parts of the item you pick with parents. Filter the parts themselves with FQ.

```csharp
var cheapPartsOfOneItem = new QueryBuilder(
    new Q(new ChildOf(parents: new ByField("id", itemId))),
    new FQ(new ByRange<Part>(nameof(Part.Price), null, 20)));

var parts = await _items.GetAsync<Part>(cheapPartsOfOneItem, ignoreDefaultQueries: true);
```

- The results are parts, so read them with GetAsync<Part>.
- Pass ignoreDefaultQueries: true. A default query like soft delete's active check would otherwise be applied to the parts, which don't have that field.
- Without a filter for all parents, ParentWhich and ChildOf use every top-level document, which is what you want unless your parents are nested too.
- Put other conditions in FQ, not in Q. Solr can't combine a ParentWhich or ChildOf query with anything else inside Q.

**Changing children.**

- To change one child with an atomic update, include the parent's id in Solr's _root_ field. Without it, Solr refuses the update.

  ```csharp
  public class PartUpdate : ISolrDocument<string>
  {
      [SolrFieldName("id")]
      public string Id { get; set; } = string.Empty;

      [SolrFieldName("_root_")]
      public string? ParentId { get; set; }

      [SolrFieldName("price_d")]
      public IUpdate? Price { get; set; }
  }

  await _items.UpdateAsync(new PartUpdate { Id = partId, ParentId = itemId, Price = new Set(25.0) });
  ```

  Always set _root_ on SolrCloud. Without it, standalone Solr refuses the update, but SolrCloud may send it to a different shard, report success and save a stray copy of the child as its own document.

- To add a child, update the parent with `Parts = new Add(new[] { newPart })`.
- To remove a child, update the parent with `Parts = new Remove(new Part { Id = partId })`. Deleting a child by its id doesn't work: Solr says it succeeded but keeps the child.

## More setup options

- **The same type in two cores.** Register the second one with a key, then inject it with `[FromKeyedServices("archive")]`.

  ```csharp
  .AddSolrRepository<string, Item>("archive", options => options.CoreName = "items_archive")
  ```

- **A second Solr server.** Give it a name and add its repositories to it.

  ```csharp
  builder.Services.AddSolrCore("reporting", options => options.BaseAddress = new Uri("http://reports:8983/"))
      .AddSolrRepository<string, Report>("reports");
  ```

- **Settings from appsettings.json.** `AddSolrCore(options => builder.Configuration.GetSection("Solr").Bind(options))`
- **Basic authentication.** Each server has its own HttpClient, which you can reach through `.HttpClient` on the builder. Add the login there. Keep the password in your configuration, not in code.

  ```csharp
  var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}"));
  builder.Services.AddSolrCore(options => options.BaseAddress = new Uri("http://localhost:8983/"))
      .AddSolrRepository<string, Item>("items")
      .HttpClient.ConfigureHttpClient(client => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials));
  ```

- **Retries.** Add Microsoft's standard resilience handler to the same `.HttpClient`, from the Microsoft.Extensions.Http.Resilience package:

  ```csharp
  builder.Services.AddSolrCore(options => options.BaseAddress = new Uri("http://localhost:8983/"))
      .AddSolrRepository<string, Item>("items")
      .HttpClient.AddStandardResilienceHandler();
  ```

  - It retries searches and writes when Solr is briefly unavailable.
  - SolrCore sends searches as POST, so turning off retries for unsafe methods with `options.Retry.DisableForUnsafeHttpMethods()` turns them off for searches too.
  - Repeating an add, a Set, an AddDistinct or a Remove is safe, because the second try leaves the document the same. Repeating an Increment, or an Add to a list, can apply it twice if the first try reached Solr before failing.
  - The standard handler gives each try 10 seconds and the whole request 30. A large batch or a slow query can need more, so raise `options.AttemptTimeout` and `options.TotalRequestTimeout` to match SolrServerOptions.Timeout, which is 100 seconds by default.
- **Health checks.** `.AddHealthCheck()` adds a check for ASP.NET Core health endpoints:

  ```csharp
  builder.Services.AddHealthChecks();
  builder.Services.AddSolrCore(options => options.BaseAddress = new Uri("http://localhost:8983/"))
      .AddSolrRepository<string, Item>("items")
      .AddHealthCheck();
  app.MapHealthChecks("/health");
  ```

  - It pings every core registered on that server, using the same HttpClient, so the login and retry settings apply.
  - Without cores it checks that the server answers.
  - It's named "solr", or "solr-{server name}" for a named server. Pass a name, a failure status like HealthStatus.Degraded, tags or a timeout to change that.
- **Tracing.** SolrCore records a span for each request to Solr. Add its source to OpenTelemetry, from the OpenTelemetry.Extensions.Hosting package:

  ```csharp
  builder.Services.AddOpenTelemetry()
      .WithTracing(tracing => tracing.AddSource(SolrCoreTracing.ActivitySourceName));
  ```

  - Spans are named like `select items` or `update items`, with the core, the operation, the server and Solr's status code as tags.
  - A failed request marks the span as an error.
  - The query and the documents aren't recorded, because they can hold user data. A Solr error records only its status code, because Solr's message can repeat the query.
  - The HttpClient's own spans show up under SolrCore's when you add HttpClient tracing too.
- **Your own serializer or write hook.** Use `.UseSerializer<T>()` and `.UseWriteInterceptor<T>()`.
- **Created and updated values.** The Ebasoft.SolrCore.EntityDefaults add-on runs an EbaSoft.EntityDefaults entity setter before every write: `.AddEntityDefaults<EntitySetter>()`.
- **Overwrite protection.** If you want SolrCore to give new documents an id that isn't already in Solr, implement ISolrId and set UseOverwriteProtection = true on the repository. It costs an extra query for every 500 documents you add, so it's off by default.

## Native AOT

SolrCore works in apps published with Native AOT or trimming, on .NET 9 or later. It's opt-in. Without it, SolrCore uses reflection the way it always has, so other apps don't need to change anything.

Native AOT apps can't use reflection to read and write JSON. Instead, you give SolrCore a JSON context, a class that System.Text.Json's source generator fills in when you build.

1. List the response type of each document class in a context:

   ```csharp
   [JsonSerializable(typeof(SolrResponse<Item>))]
   internal partial class AppJsonContext : JsonSerializerContext
   {
   }
   ```

2. Pass it to SolrCore:

   ```csharp
   builder.Services.AddSolrCore(options => options.BaseAddress = new Uri("http://localhost:8983/"))
       .AddSolrRepository<string, Item>("items")
       .UseJsonContext(AppJsonContext.Default);
   ```

What else goes in the context:

- `SolrResponse<T>` for every other class you read, like the T in `GetAsync<T>`.
- `SolrResponse<ScoredDocument<Item>>` if you use ToScoredListAsync.
- Each class you pass to UpdateAsync, like `[JsonSerializable(typeof(ItemPriceUpdate))]`.
- The value inside an atomic update like Set, if it isn't one of these, or an array or List of them: string, int, long, float, double, decimal, bool, DateTime, DateTimeOffset, DateOnly or Guid. SolrCore covers those itself.

Things to know:

- If a type is missing, SolrCore throws a NotSupportedException that names the `[JsonSerializable]` line to add. Run your tests with the context to find these before you publish.
- Use `JsonStringEnumConverter<Color>` for enums saved by name, not `JsonStringEnumConverter`. Only the generic one works in Native AOT, and the source generator warns about the other. LINQ searches find enums saved by name the same way as before.
- SolrCore reads and writes with its own JSON options, so most of `[JsonSourceGenerationOptions]` on your context doesn't apply. A naming policy, converters listed there, and the ignore and number settings are left out. UseStringEnumConverter = true does apply, and LINQ searches those enums by name too.
- Leave GenerationMode at its default. SolrCore renames each property to its Solr field name, which needs the metadata that `GenerationMode = JsonSourceGenerationMode.Serialization` leaves out. With it, writes throw an InvalidOperationException from System.Text.Json.
- The context is used for every Solr server in the app, the same as UseSerializer. If you call both, the one called last wins.
- An app published with Native AOT that doesn't call UseJsonContext throws on its first read or write, with a message saying to call it.
- In Native AOT, .NET interprets the lambda you pass to Select rather than compiling it, which is slower.
- .NET 8 isn't supported, because its source generator doesn't pass SolrFieldName on to SolrCore. UseJsonContext isn't there on .NET 8.

SolrCore's tests publish a sample app with Native AOT on .NET 9, 10 and 11 for Linux and run it against Solr in Docker. The serializer, repository and LINQ unit tests also run a second time through a JSON context, and so do the integration tests for spell checking, collapsing, autocomplete, the suggester, every saved type, atomic updates, nested documents, vector search and More Like This, against Solr 9 and 10, standalone and SolrCloud.

## What's supported

Supported now:

- Adding, querying, atomic updates and deleting
- Soft deletes
- Facets, including keeping the other choices visible
- Highlighting
- Spell checking
- Autocomplete, from search results or from Solr's suggester
- Grouping
- Collapsing
- Vector search
- More like this
- Going through every result with cursor paging
- Nested documents and ParentWhich queries
- Several cores and several Solr servers in one app
- Solr 9 and Solr 10, standalone or SolrCloud
- Basic authentication
- Health checks and OpenTelemetry tracing
- Native AOT and trimming, on .NET 9 or later

## How SolrCore was built

I wrote SolrCore myself from 2023 through the 8.0.0 release in 2024. That code is at [a5b0439](https://github.com/jeff-yaeger/SolrCore/tree/a5b0439). It covers:

- The connection and the generic repository.
- QueryBuilder and its query parts, including nested document queries like ParentWhich and ChildOf.
- Atomic updates: Set, Add, AddDistinct, Increment and Remove.
- Default queries, field name translations with SolrFieldName, and the JSON serializer.
- The optional check for duplicate ids.

Starting with version 11, I've built SolrCore with Claude Code. I decided what went in, reviewed the changes, asked for the testing I wanted, and ran the releases. Claude wrote most of the code, tests and docs for:

- **11.0:** the move to .NET 8 through 11, the AddSolrCore setup, CI against Solr 9 and 10 and SolrCloud, and the fixes in the changelog.
- **11.1:** LINQ queries, cursor paging, facets, highlighting, grouping, vector search, and the tests that compare LINQ results with plain C#.

Every commit Claude worked on ends with a `Co-Authored-By: Claude` line, so the history shows which work is which.

## Versions

The package's major version matches the newest .NET it supports. Version 11 supports .NET 8, 9, 10 and 11. If you're on .NET Framework or .NET Standard, use version 8.0.0.

The changelog is in [SolrCore/README.md](SolrCore/README.md).

## Working on SolrCore

- Start Solr with `docker compose up -d`. Use `SOLR_VERSION=10 docker compose up -d -V` for Solr 10.
- Two more Solr setups are there when you need them. `docker compose up -d solrcloud` starts SolrCloud with two shards on port 8984. `docker compose up -d solr-auth` starts Solr with basic authentication on port 8985. To run the tests against SolrCloud, set SOLRCORE_SOLR_URL to `http://localhost:8984/`.
- Add `-V` whenever you switch Solr versions. It starts with empty cores, because Solr 9 can't open an index that Solr 10 wrote.
- Run the tests with `dotnet test`. The integration tests are skipped if Solr isn't running.
- The tests run on .NET 10 by default. To run them on another version, set TestTargetFrameworks to `net8.0;net9.0;net10.0;net11.0` and pass `--framework`. Run one version at a time, since they share the same Solr cores.
- SolrCorePackageTests checks the real packages the way a user gets them. Run `dotnet pack SolrCore -o artifacts` and `dotnet pack SolrCore.EntityDefaults -o artifacts`, then `dotnet run --project SolrCorePackageTests --framework net10.0`. Delete SolrCorePackageTests/packages before running it again on a new pack of the same version, or it reuses the old one.
- SolrCoreAotTests is a small app that uses SolrCore with Native AOT. `dotnet run --project SolrCoreAotTests` runs it with reflection-based JSON and dynamic code turned off, the way Native AOT does. To build it natively on Linux, run `dotnet publish SolrCoreAotTests --framework net10.0 --runtime linux-x64 --output aot`, then `./aot/SolrCoreAotTests`. It uses the test core and prints PASS when everything worked.
- CI runs all of this on every .NET version against Solr 9 and 10, and the publish workflow runs it again before anything goes to NuGet.
- Building for .NET 11 needs the .NET 11 SDK. Without it, set LibraryTargetFrameworks to `net8.0;net9.0;net10.0`.
- Code style rules are in .editorconfig, so your editor and the build both follow them.
- The SolrCoreWeb project is a small sample app that uses the test and other_test cores from the Docker setup.

## The private jet fund

SolrCore is free and MIT licensed. If it saved you a headache, you can chip in toward the developer's private jet on [Ko-fi](https://ko-fi.com/jeffyaeger).

![Private jet fund](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fultimatehardcoder.github.io%2Fjet-fund.json&query=%24.raised&prefix=%24&suffix=%20of%20%2475%2C000%2C000&label=private%20jet%20fund)
