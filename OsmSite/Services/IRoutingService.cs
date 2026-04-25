using OsmSite.Models;

namespace OsmSite.Services;

public interface IRoutingService
{
    Task<string> CalculateRouteGeoJsonAsync(
        CoordinatePair from,
        CoordinatePair to,
        string profile,
        CancellationToken cancellationToken);
}
