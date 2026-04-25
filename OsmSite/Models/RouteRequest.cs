namespace OsmSite.Models;

public sealed class RouteRequest
{
    public Guid? FromMarkerId { get; init; }

    public Guid? ToMarkerId { get; init; }

    public CoordinateRequest? From { get; init; }

    public CoordinateRequest? To { get; init; }

    public string Profile { get; init; } = "car";
}
