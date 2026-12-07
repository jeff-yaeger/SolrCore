using SolrCore;
using SolrCore.EntityDefaults;
using SolrCoreWeb.Data;
using SolrCoreWeb.Models;

var builder = WebApplication.CreateBuilder(args);

var solrBaseAddress = builder.Configuration["Solr:BaseAddress"] ?? "http://localhost:8983/";
builder.Services.AddHttpClient("SolrCore", httpClient => { httpClient.BaseAddress = new Uri(solrBaseAddress); });

builder.Services.AddHttpContextAccessor()
    .AddSolrCore<string, Item>("test", useOverwriteProtection: true)
    .AddSolrCore<string, OtherItem>("other_test", false)
    .AddSolr()
    .AddSolrEntityDefaults<EntitySetter>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.Run();
