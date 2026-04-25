namespace OsmSite.Models;

public sealed class CoordinateRequest
{
    public double Lat { get; init; }

    public double Lon { get; init; }

    public string? Label { get; init; }
}
