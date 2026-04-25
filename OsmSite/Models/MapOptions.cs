namespace OsmSite.Models;

public sealed class MapOptions
{
    public const string SectionName = "Map";

    public string ClientLibrary { get; init; } = "Leaflet";

    public string TileUrlTemplate { get; init; } = "/tiles/{z}/{x}/{y}.png";

    public string Attribution { get; init; } = "&copy; OpenStreetMap contributors";

    public DefaultViewOptions DefaultView { get; init; } = new();

    public BoundsOptions Bounds { get; init; } = new();

    public string[] SearchCountryCodes { get; init; } = ["de", "at", "ch", "fr", "be", "nl"];
}

public sealed class DefaultViewOptions
{
    public double Lat { get; init; } = 50.9406;

    public double Lon { get; init; } = 7.0116;

    public int Zoom { get; init; } = 5;
}

public sealed class BoundsOptions
{
    public double West { get; init; } = -5.5;

    public double South { get; init; } = 42.0;

    public double East { get; init; } = 16.5;

    public double North { get; init; } = 55.6;
}
