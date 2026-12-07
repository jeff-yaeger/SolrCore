# SolrCore.EntityDefaults

Connects [EbaSoft.EntityDefaults](https://www.nuget.org/packages/EbaSoft.EntityDefaults) to [Ebasoft.SolrCore](https://www.nuget.org/packages/Ebasoft.SolrCore). Your IEntitySetter runs before every add, update and delete, so values like the created date, created user and last updated user are filled in for you.

```csharp
builder.Services.AddSolrCore(options => options.BaseAddress = new Uri("http://localhost:8983/"))
    .AddSolrRepository<string, Item>("items")
    .AddEntityDefaults<EntitySetter>();
```

Before version 11 this lived inside Ebasoft.SolrCore as `AddSolr(setter: typeof(EntitySetter))`. It moved here so SolrCore doesn't depend on EntityDefaults for people who don't use it.

## Deletes

What a delete does depends on the type you pass to DeleteAsync<TDelete>:

- **ISolrDeleteAsUpdate:** SolrCore creates a TDelete with only its Id set, then runs your IEntitySetter on it as a delete. That's where IOnDelete can set Active to false, the last updated user, and anything else you want to record.
- **ISolrSoftDelete:** SolrCore sets the document's Active field to false. The rest of the document is kept.
- **Anything else:** the document is removed from Solr.

```csharp
public class ItemUpdate : SolrEntity<ItemUpdate>, ISolrDocument<string>, ISolrDeleteAsUpdate, IOnDelete<string>, IOnUpdate<string>
```
