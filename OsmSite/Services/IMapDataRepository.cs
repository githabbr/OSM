using OsmSite.Models;

namespace OsmSite.Services;

public interface IMapDataRepository
{
    Task<string> GetMarkersGeoJsonAsync(MapQueryParameters query, CancellationToken cancellationToken);

    Task<string> GetRoutesGeoJsonAsync(MapQueryParameters query, CancellationToken cancellationToken);

    Task<IReadOnlyList<MarkerTypeItem>> GetMarkerTypesAsync(CancellationToken cancellationToken);

    Task<string?> FindStoredRouteAsync(Guid fromMarkerId, Guid toMarkerId, CancellationToken cancellationToken);

    Task<CoordinatePair?> GetMarkerCoordinateAsync(Guid markerId, CancellationToken cancellationToken);
}
