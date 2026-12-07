# SolrCore.EntityDefaults

Connects [EbaSoft.EntityDefaults](https://www.nuget.org/packages/EbaSoft.EntityDefaults) to [Ebasoft.SolrCore](https://www.nuget.org/packages/Ebasoft.SolrCore). Your `IEntitySetter` runs before every add, update and delete, so values like created date, created user and last updated user are filled in for you.

```csharp
builder.Services.AddSolrCore(options => options.BaseAddress = new Uri("http://localhost:8983/"))
    .AddSolrRepository<string, Item>("items")
    .AddEntityDefaults<EntitySetter>();
```

## Deletes

A delete sends an update instead of removing the document when the type passed to `DeleteAsync<TDelete>` implements one of these:

- `ISolrDeleteAsUpdate`: SolrCore creates a `TDelete` with only its `Id` set and runs your `IEntitySetter` on it as a delete, so `IOnDelete` can set `Active = new Set(false)`, the last updated user, and so on.
- `ISolrSoftDelete`: SolrCore sets the document's `Active` field to `false` with an atomic update.

Any other type is removed from Solr.

```csharp
public class ItemUpdate : SolrEntity<ItemUpdate>, ISolrDocument<string>, ISolrDeleteAsUpdate, IOnDelete<string>, IOnUpdate<string>
```
