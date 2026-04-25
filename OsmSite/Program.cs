using Microsoft.Extensions.Options;
using Npgsql;
using OsmSite.Models;
using OsmSite.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddHealthChecks();

builder.Services.Configure<MapOptions>(builder.Configuration.GetSection(MapOptions.SectionName));
builder.Services.Configure<ExternalServicesOptions>(builder.Configuration.GetSection(ExternalServicesOptions.SectionName));

var externalServices = builder.Configuration
    .GetSection(ExternalServicesOptions.SectionName)
    .Get<ExternalServicesOptions>() ?? new ExternalServicesOptions();

if (IsPostgresProvider(externalServices.DataProvider))
{
    var connectionString = builder.Configuration.GetConnectionString("Postgres")
        ?? throw new InvalidOperationException("Missing connection string 'Postgres'.");

    builder.Services.AddSingleton(sp =>
    {
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
        return dataSourceBuilder.Build();
    });

    builder.Services.AddScoped<IMapDataRepository, PostgresMapDataRepository>();
}
else
{
    builder.Services.AddHttpClient<OverpassMapDataRepository>((sp, client) =>
    {
        var options = sp.GetRequiredService<IOptions<ExternalServicesOptions>>().Value;
        client.BaseAddress = new Uri(options.OverpassBaseUrl.TrimEnd('/') + "/");
        client.Timeout = TimeSpan.FromSeconds(25);
    });
    builder.Services.AddScoped<IMapDataRepository, OverpassMapDataRepository>();
}
builder.Services.AddHttpClient<RoutingProxyService>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<ExternalServicesOptions>>().Value;
    client.BaseAddress = new Uri(options.GraphHopperBaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddHttpClient<OsrmRoutingProxyService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddScoped<IRoutingService>(sp =>
{
    var options = sp.GetRequiredService<IOptions<ExternalServicesOptions>>().Value;
    return IsOsmDeRouting(options.RoutingProvider)
        ? sp.GetRequiredService<OsrmRoutingProxyService>()
        : sp.GetRequiredService<RoutingProxyService>();
});
builder.Services.AddHttpClient<GeocodingProxyService>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<ExternalServicesOptions>>().Value;
    client.BaseAddress = new Uri(options.NominatimBaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddHttpClient<TileProxyService>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<ExternalServicesOptions>>().Value;
    var baseUrl = IsOsmDeTiles(options.TileProvider)
        ? options.OsmDeTilesBaseUrl
        : options.TilesBaseUrl;

    client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(20);
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

static bool IsPostgresProvider(string provider)
{
    return string.Equals(provider, "Postgres", StringComparison.OrdinalIgnoreCase);
}

static bool IsOsmDeRouting(string provider)
{
    return string.Equals(provider, "OsmDe", StringComparison.OrdinalIgnoreCase)
        || string.Equals(provider, "OSRM", StringComparison.OrdinalIgnoreCase);
}

static bool IsOsmDeTiles(string provider)
{
    return string.Equals(provider, "OsmDe", StringComparison.OrdinalIgnoreCase);
}
