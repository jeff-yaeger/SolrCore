# SolrCore

A lightweight Apache Solr client for .NET 8, 9, 10 and 11. It talks to Solr in JSON only and plugs into the normal .NET dependency injection setup.

```csharp
builder.Services.AddSolrCore(options => options.BaseAddress = new Uri("http://localhost:8983/"))
    .AddSolrRepository<string, Item>("items");
```

Then inject ISolrRepository<string, Item> wherever you need it. The full guide, with querying, atomic updates, soft deletes and nested documents, is at https://github.com/jeff-yaeger/SolrCore.

To fill in created and updated values before every write, add [Ebasoft.SolrCore.EntityDefaults](https://www.nuget.org/packages/Ebasoft.SolrCore.EntityDefaults).

Tested against Solr 9.11 and 10.1, standalone and SolrCloud.

Changes:

v11.6.1 -

- Fixed SolrCommit.Within with a delay of zero or under a millisecond. It sent commitWithin=0, which Solr ignores, so the write only became searchable when the core's own autocommit ran. It now sends 1 ms, and other delays are rounded up to whole milliseconds instead of down.
- Changed SolrCommit.Within to throw an ArgumentOutOfRangeException for a delay over about 24.8 days. Solr rejected those with a 400 on every write.

v11.6.0 -

- Added collapsing: `.CollapseBy(item => item.ProductCode)` keeps the first result for each value, in the query's order, and `includeCollapsed: 5` returns the others through `response.GetCollapsed(value)`. QueryBuilder has Collapse.
- Added AutocompleteAsync: `.AutocompleteAsync(item => item.Name, "bik")` returns the values of a property that start with the text, then values with a later word that does, counted over the query's matches. It needs no change to Solr. QueryBuilder has Autocomplete, read through `response.Completions`.
- Added SuggestAsync and BuildSuggesterAsync to the repository, which ask Solr's suggester at a /suggest handler. It needs a one-time change to Solr's config, which the README shows.
- Added a QueryAsync to ISolrConnection that takes a handler name, for the suggester. It and the new repository methods have default bodies, so connections and repositories of your own still build. A connection of your own sends only searches to select until it implements it.
- Made CompletionResultsConverter public, so the source generator in an app can use it.
- Fixed SolrException's message on Solr 10 SolrCloud. It only named the shard that failed, and now has the shard's own message after it, as on Solr 9.
- Fixed reading spell check results when the /select handler's defaults set json.nl to arrarr or arrmap. It threw an exception, because SolrCore only read Solr's flat and map styles.

v11.5.0 -

- Added Native AOT and trimming support on .NET 9 or later. Call `.UseJsonContext(AppJsonContext.Default)` with a JSON context that lists `SolrResponse<Item>` for each document class. The README shows what else goes in it. Apps that don't call it keep using reflection as before.
- Made FacetResultsConverter, SpellCheckResultsConverter, SolrValueTextConverter and ScoredDocumentConverterFactory public, so the source generator in an app can use them.
- Fixed spell checking reading the user's text as query syntax. Solr checks each correction by searching for it, so a minus, AND, OR, NOT or field:value changed that search, and a user could test fields you didn't pass. The text is now read as plain words. Text like "-bkie" or "bkie name_s:Bell" gets different corrections than in 11.4.0, and text like "bkie - helmt" or "bkie helmt?" now gets corrections where it got none.
- Changed how a custom serializer from UseSerializer reads ids. When SolrCore looks up ids, before a soft delete by query or for overwrite protection, it now asks the serializer for each id on its own instead of for a whole response.

v11.4.0 -

- Added spell checking: `.SpellCheck(searchText, item => item.Description)` in LINQ, or SpellCheck in QueryBuilder, returns corrections for what the user typed and suggestions for each misspelled word. Solr only returns a correction when a document has every word of it. It needs a one-time change to Solr's config, which the README shows.
- Fixed the README, which said `==` on a text field finds documents with every word. It finds documents with any of the words, and always has. To require each word, join them with `&&`.

v11.3.0 -

- Added More Like This: `_items.SearchSimilar(item.Id, item => item.Description).Take(5).ToListAsync()` finds the documents that share the most words with one document. QueryBuilder has the MoreLikeThis query.
- Added tracing. Each request to Solr is a span under the "SolrCore" ActivitySource, `SolrCoreTracing.ActivitySourceName`, with OpenTelemetry's database tags. Queries and documents aren't recorded.
- Added IncludeChildren to LINQ: `.IncludeChildren(item => item.Parts, part => part.Price < 20, limit: 5)` returns nested documents with each result, which LINQ couldn't do before. To sort or page the children, write it the way EF Core's Include works: `.IncludeChildren(item => item.Parts.OrderBy(part => part.Price).Take(5))`.
- Added sorting and paging of children to QueryBuilder: `new Child(nameof(Item.Parts), new Sort<Part>(nameof(Part.Price)), new Limit(5))` inside FL returns each item's parts the way IncludeChildren does. A Child without a property name works as before.
- Added `Solr.Boost` for LINQ: `.Search(item => Solr.Boost(item.Name == "Bike", 2) || item.Name == "Scooter")`.
- Changed Any in a LINQ Search to count toward the score, by its best matching child. It used to add nothing, so the order of results can change for searches that use Any. Where is unaffected.
- Fixed grouping on SolrCloud returning groups with missing documents and too low a NumFound, when a group's documents were on more than one shard. SolrCore now sends facet=true with every grouped search, which makes Solr ask every shard for each group's documents. The group count can still be too high on SolrCloud, as the README explains.
- Fixed Boost in QueryBuilder writing the number in the current culture, like `^1,3` on a German machine, and rounding it to one decimal place.
- SolrCore now logs a warning when a QueryBuilder part isn't a Solr parameter, like a ByField outside Q or FQ. Solr ignores those parts.
- Fixed searching for the values AND, OR or NOT, which Solr rejected with a 400 because it read them as operators. ByField and LINQ now escape them.
- Fixed DateOnly properties throwing when read back from a Solr date field, and searches on DateOnly and TimeOnly finding nothing. A DateOnly is searched as midnight UTC.
- Fixed saving NaN and infinity, which threw before anything was sent. They're now saved and read as the strings Solr uses, like "NaN".
- Fixed LINQ searches on enums saved by name finding nothing. A `[JsonConverter]` like JsonStringEnumConverter on the property or the enum type saves the name, but LINQ always searched for the number. LINQ now writes the value with that converter. Comparing such an enum with `<` or `>` now throws a NotSupportedException instead of sending a search that compares names as text.
- Documented that ByField writes an enum by its name, so for enums saved as numbers, pass the number.
- Fixed reading a document with exactly one nested document, which threw a JsonException. Solr sends a single child as an object instead of a list. This affected QueryBuilder's Child as well as IncludeChildren.

v11.2.0 -

- Fixed DeleteAsync with a query leaving nested documents behind. Deleting parents by query now deletes their nested documents too, the way deleting by id always has. Types without nested document properties send the same query as before.
- Added stats to facets: `.FacetStat(item => item.Price, FacetStatistic.Average)`, read with `response.GetStat(item => item.Price, FacetStatistic.Average)`. They work inside buckets, and with excludeTag for price sliders. QueryBuilder has StatFacet.
- Added DeleteAsync to LINQ: `_items.Where(item => item.Created < cutoff).DeleteAsync()`.
- Added `.AddHealthCheck()` to AddSolrCore, which pings each core for ASP.NET Core health checks. SolrCore now depends on Microsoft.Extensions.Diagnostics.HealthChecks.
- Documented retries with Microsoft's standard resilience handler, including which writes are safe to repeat.
- Corrected the grouping docs: on SolrCloud a group can also be missing documents, not just give a high group count, unless each value's documents are on one shard.
- Added XML documentation to every public type and member, so IntelliSense explains what each one does in Solr and when it throws.

v11.1.0 -

- Added LINQ queries: `_items.Where(item => item.Price > 10).OrderBy(item => item.Price).Take(20).ToListAsync()`. Add `using SolrCore.Linq;`.
- Where and Search take lambdas or any SolrCore query, so the two styles mix. ToQueryBuilder turns a LINQ query into a QueryBuilder.
- Added AsAsyncEnumerable for reading every match with Solr's cursor paging: `await foreach (var item in _items.Where(item => item.Active).AsAsyncEnumerable())`. SolrCore adds the id to the sort, which cursor paging needs.
- Added facets: FacetBy, FacetByRange and FacetByQuery in LINQ, and JsonFacet in QueryBuilder. Read the counts with `response.GetBuckets(item => item.Brand)` or `response.Facets`.
- Facets can ignore a tagged filter, so other choices keep their counts after the user picks one: `.Where(item => brands.Contains(item.Brand), tag: "brand").FacetBy(item => item.Brand, excludeTag: "brand")`. QueryBuilder has TaggedFQ and ExcludeTag on each facet.
- Added highlighting: `.Search(...).Highlight(item => item.Description)`, then `response.GetSnippets(item.Id, item => item.Description)`. Snippets are HTML-escaped, with only the `<em>` around matches left as HTML. QueryBuilder has HL.
- Added grouping: `.OrderBy(item => item.Price).GroupBy(item => item.Brand, perGroup: 3).ToListAsync()` returns the best 3 of each brand. QueryBuilder has Group. On SolrCloud the total group count can be too high, as the README explains.
- Added vector search: `.SearchNearest(item => item.Embedding, queryEmbedding, topK: 10)`. QueryBuilder has Knn. Your schema needs a DenseVectorField.
- OrderBy in LINQ puts documents with a missing value where C# puts null: first ascending, last descending. It sorts on `exists(field)` first for properties that can be null.
- Facets can have facets inside each bucket: `.FacetBy(item => item.Brand, subFacets: brand => brand.FacetByRange(item => item.Price, 0, 500, 100))`. QueryBuilder facets have SubFacets. Read the facets inside a query facet with `response.Facets.GetFacets(name)`.
- Added Any and All on nested documents: `.Where(item => item.Parts.Any(part => part.Price > 100))`. `item.Parts != null` means the item has at least one part.
- Added Select, which asks Solr only for the fields the lambda reads: `.Select(item => new { item.Name, item.Price })`.
- Added ToScoredListAsync, which returns each document with its score.
- SolrResponse has new Facets, Highlighting and Grouped properties. If your app sends a SolrResponse out as JSON, that JSON now includes "facets", "highlighting" and "grouped".
- Nothing changed for existing queries. QueryBuilder works the same as before.

v11.0.2 -

- Fixed the first search after an app starts returning soft-deleted documents. The soft delete check is set up in the entity's static constructor, and .NET hadn't run it yet. Each repository now runs it when it's created.

v11.0.1 -

Use this instead of 11.0.0. Version 11.0.0 went out without the last round of fixes, including the one where Set(null) wiped the whole document. The list below compares 11.0.1 with 8.0.0.

This is a big release with breaking changes. If you're upgrading from 8.0.0 or earlier, go through this list first.

Breaking changes:

- Only targets .NET 8, 9, 10 and 11. If you're on .NET Framework or .NET Standard, stay on 8.0.0.
- Setup changed. Use AddSolrCore(options => ...) and then AddSolrRepository<TKey, TEntity>(...) for each core. This replaces AddHttpClient("SolrCore", ...), AddSolrCore<TKey, TEntity>(coreName) and AddSolr().
- Newtonsoft was removed. Newtonsoft attributes like JsonObject are ignored now. Null values are left out automatically.
- The EbaSoft.EntityDefaults support moved to its own package. Install Ebasoft.SolrCore.EntityDefaults and call .AddEntityDefaults<YourSetter>() on the builder.
- Soft delete uses ISolrSoftDelete instead of ISoftDelete.
- Delete types implement ISolrDocument<TKey> instead of IEntity<TKey>. Types that should send an update when deleted implement ISolrDeleteAsUpdate instead of relying on IOnDelete<TKey>.
- Add, update and delete return Task instead of Task<bool>. If Solr rejects a request, they throw a SolrException.
- The bool commit parameter was replaced by SolrCommit. The default changed from a hard commit on every write to a commit within one second.
- Overwrite protection is off by default. If you relied on it to create ids, set UseOverwriteProtection = true on the repository. Otherwise Solr will reject documents without an id.
- Values in ByField and ByRange are escaped now. If you passed wildcards like "Bik*", use the new Raw query instead.
- GetAsync takes a QueryBuilder.
- Renamed SortEnum to SortDirection, QOperatorEnum to QueryOperator, and Path to NestPath. Path clashed with System.IO.Path in every project that uses implicit usings.
- DocResponse.NumFound is a long.
- Queries without Rows return 10 results, Solr's own default, instead of 100,000. If you relied on getting everything, set DefaultRows on the server or the repository, or add Rows to the query.
- Rows needs a number. new Rows() used to mean 100,000.
- A null value in ByField throws an ArgumentNullException. It used to send a query Solr couldn't read.
- IQuote has a new RenderQuoted method. This only matters if you wrote your own IQuote.
- Default queries with And, like soft delete's active check, are sent as filter queries (fq) instead of being added to your query. Results are the same, but they no longer change the score.
- ParentWhich and ChildOf without a parent filter use every top-level document. They used to use every document, which Solr rejected or matched nothing with.
- Start can't be negative.

Added:

- Added support for the same type in several cores, and for several Solr servers in one app.
- Added options for each repository: core name, overwrite protection and default commit.
- Added ISolrWriteInterceptor, which runs before every add, update and delete.
- Added the Raw query for wildcards and your own Solr syntax.
- Added request logging at the Debug level through ILogger.
- Added a CancellationToken to every repository method.
- ByRange accepts numbers and dates, and a null or "*" bound is open.
- Added DefaultRows to the server and repository options, so you can change how many results a query returns without adding Rows to every query.
- Added NextCursorMark to SolrResponse.
- Added a parents option to ChildOf, for choosing which parents to return the children of.

Changed:

- Switched to System.Text.Json.
- Queries are sent as a form POST, so long queries and special characters work.
- Deleting by id uses Solr's delete by id, which also removes nested documents.
- Dates are sent in UTC and keep their milliseconds.
- SameOperatorQuery puts a space between its clauses.

Fixed:

- Fixed dates being sent on a 12-hour clock. 1 PM was sent to Solr as 01.
- Fixed numbers in queries depending on the machine's language settings. A German machine sent 5.5 as 5,5.
- Fixed a soft delete through a full entity type replacing the whole document.
- Fixed range updates losing values set by the entity setter when given something like items.Select(...).
- Fixed GetAsync<TResult> not translating field names.
- Fixed failed requests silently returning false or an empty result.
- Fixed queries with several clauses only matching the last clause when the type had a default query, like soft delete's active filter.
- Fixed overwrite protection failing on batches over 1,024 documents.
- Fixed new Set(null) wiping the whole document instead of clearing one field.
- Fixed an Or or And query losing its parentheses after being rendered once, which changed what it matched if you used it again.
- Fixed SameOperatorQuery permanently switching its ByField queries to quoted.
- Fixed an empty string in ByField sending a query Solr couldn't read.
- Fixed soft deletes by query and DeleteAll stopping at 100,000 documents. They now page through every match.
- Fixed ParentWhich and ChildOf failing with a syntax error when the type had a default query, like soft delete's active check.
- Fixed MinusNestPath changing the NestPath passed to it, which added an extra /* each time it was reused.
- Fixed HTML error pages, from Solr or a proxy, filling the SolrException message with raw HTML.
- Fixed a 200 OK response that isn't JSON throwing a confusing JsonException.

v8.0.0 -

Updated package versions for .NET 8.


v7.0.0 -

Upgraded package versions. Synced with .NET version.

v1.0.11 -

Changed extension methods now return the service collection so they can be chained together.

Changed entity setter to be generic to fix issue of entity id being fixed to the same type as the user id. 

v1.0.10 -

Added optional checking for duplicate ids.

Changed Translations dictionary to concurrent.

Added test controllers for IOnAdd<> types.

Made repository more generic for expanded use.

Fixed delete to work with items that have children. 

v1.0.9 -

Added Parent Which and Child Of Solr queries.

Added support for typed queries so you can use child field names.

Added filter to ignore default queries.

Added optional quotes around ByField queries.

Moved Entity Setter to EntityDefaults package.

Added commit option to all non GET Repository actions