# SolrCore

A lightweight Apache Solr client for .NET 8, 9, 10 and 11 that speaks JSON only.

```csharp
builder.Services.AddSolrCore(options => options.BaseAddress = new Uri("http://localhost:8983/"))
    .AddSolrRepository<string, Item>("items")
    .AddSolrRepository<string, Order>(options =>
    {
        options.CoreName = "orders";
        options.DefaultCommit = SolrCommit.Soft;
    });
```

Inject `ISolrRepository<string, Item>` wherever you need it.

- **Same type, second core:** `.AddSolrRepository<string, Item>("archive", options => options.CoreName = "items_archive")`, then inject it with `[FromKeyedServices("archive")]`.
- **Second Solr server:** `builder.Services.AddSolrCore("reporting", options => options.BaseAddress = ...)` and add its repositories to that builder.
- **Authentication or retries:** add handlers to the server's `HttpClient`, for example `.HttpClient.AddHttpMessageHandler<YourHandler>()`.
- **Your own serializer or write hook:** `.UseSerializer<YourSerializer>()` and `.UseWriteInterceptor<YourInterceptor>()`.
- **Created and updated values:** to fill these in before every write, add [Ebasoft.SolrCore.EntityDefaults](https://www.nuget.org/packages/Ebasoft.SolrCore.EntityDefaults).

Check out https://github.com/jeff-yaeger/SolrCore to see how the sample project is set up.

see: https://www.nuget.org/packages/Ebasoft.SolrCore

Changes:

v11.0.0 -

Targets .NET 8, 9, 10 and 11. .NET Framework and .NET Standard users can stay on 8.0.0. From now on the major version is the newest .NET the package supports.

Uses System.Text.Json. Newtonsoft is no longer a dependency, and atomic updates (Set, Add, Remove, Increment, AddDistinct) serialize correctly.

Dates are written in UTC on a 24-hour clock with milliseconds. Before this, 1 PM was sent to Solr as 01.

New setup: AddSolrCore(options => ...) followed by AddSolrRepository<TKey, TEntity>(...) for each core replaces AddHttpClient("SolrCore", ...), AddSolrCore<TKey, TEntity>(coreName) and AddSolr(). Each repository has its own options (core name, overwrite protection, default commit). The same type can be registered for several cores with a service key, and an app can talk to several Solr servers.

Removed the EbaSoft.EntityDefaults dependency. Install Ebasoft.SolrCore.EntityDefaults and call .AddEntityDefaults<YourSetter>() on the builder in place of AddSolr(setter: typeof(YourSetter)).

Added ISolrWriteInterceptor, which runs before every add, update and delete.

Soft delete is built in. Entities implement ISolrSoftDelete instead of ISoftDelete. Adding sets Active to true, and deleting sends an atomic update that sets Active to false, so the rest of the document is kept.

Delete types that should send an update instead of removing the document implement ISolrDeleteAsUpdate. They used to rely on IOnDelete<TKey>.

Delete types implement ISolrDocument<TKey> instead of IEntity<TKey>. ISolrId<TKey> now extends ISolrDocument<TKey>.

Every repository method takes an optional CancellationToken.

Failed requests throw SolrException with the status code, the request path and Solr's own error message. Add, update and delete methods return Task instead of Task<bool>, and queries no longer return an empty result when Solr fails.

The bool commit parameter is replaced by SolrCommit: None, Soft, Hard or Within(TimeSpan). The default is Within(1 second) and can be changed per repository. It used to be a hard commit on every write.

Overwrite protection is off by default. Set UseOverwriteProtection = true in the repository's options if you rely on it to generate ids.

Values in ByField and ByRange are escaped, so user input can no longer change the query. Use the new Raw query for wildcards or your own Solr syntax. Range bounds are quoted, a null or "*" bound is open, and ByRange accepts numbers and dates as well as strings.

Numbers and dates in queries are formatted the same way on every machine. A German machine used to send 5.5 as 5,5.

Queries are sent to Solr as a form POST, so long queries and special characters work. GetAsync takes a QueryBuilder.

GetAsync<TResult> now translates field names for every result type.

Deleting by id uses Solr's delete by id, which also removes the document's nested children.

DocResponse.NumFound is a long.

Requests are logged at Debug through ILogger.

Tested against Solr 9.11 and 10.1.

Renamed SortEnum to SortDirection and QOperatorEnum to QueryOperator.

Fixed range updates losing values set by the entity setter when given a deferred sequence such as items.Select(...).

Fixed deletes by id when the id contains a hyphen, such as a GUID.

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