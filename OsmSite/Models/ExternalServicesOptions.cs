namespace OsmSite.Models;

public sealed class ExternalServicesOptions
{
    public const string SectionName = "ExternalServices";

    public string DataProvider { get; init; } = "Postgres";

    public string RoutingProvider { get; init; } = "GraphHopper";

    public string TileProvider { get; init; } = "Local";

    public string TilesBaseUrl { get; init; } = "http://localhost:8081";

    public string GraphHopperBaseUrl { get; init; } = "http://localhost:8989";

    public string NominatimBaseUrl { get; init; } = "http://localhost:8083";

    public string OsmDeTilesBaseUrl { get; init; } = "https://tile.openstreetmap.de";

    public string OverpassBaseUrl { get; init; } = "https://overpass-api.de/api";

    public string OsrmCarBaseUrl { get; init; } = "https://routing.openstreetmap.de/routed-car/route/v1";

    public string OsrmBikeBaseUrl { get; init; } = "https://routing.openstreetmap.de/routed-bike/route/v1";

    public string OsrmFootBaseUrl { get; init; } = "https://routing.openstreetmap.de/routed-foot/route/v1";

    public double OverpassMaxBboxArea { get; init; } = 0.75;
}
