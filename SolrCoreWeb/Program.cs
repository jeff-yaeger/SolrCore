using SolrCore;
using SolrCore.EntityDefaults;
using SolrCoreWeb.Data;
using SolrCoreWeb.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.AddSolrCore(options => builder.Configuration.GetSection("Solr").Bind(options))
    .AddSolrRepository<string, Item>(options =>
    {
        options.CoreName = "test";
        options.UseOverwriteProtection = true;
    })
    .AddSolrRepository<string, OtherItem>("other_test")
    .AddEntityDefaults<EntitySetter>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.Run();
