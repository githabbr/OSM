using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using OsmSite.Models;
using OsmSite.Services;

namespace OsmSite.Controllers;

[ApiController]
[Route("api")]
public sealed class MapApiController : ControllerBase
{
    private readonly IMapDataRepository _repository;
    private readonly IRoutingService _routingService;
    private readonly GeocodingProxyService _geocodingProxyService;
    private readonly TileProxyService _tileProxyService;
    private readonly MapOptions _mapOptions;
    private readonly ExternalServicesOptions _externalServicesOptions;
    private readonly ILogger<MapApiController> _logger;

    public MapApiController(
        IMapDataRepository repository,
        IRoutingService routingService,
        GeocodingProxyService geocodingProxyService,
        TileProxyService tileProxyService,
        IOptions<MapOptions> mapOptions,
        IOptions<ExternalServicesOptions> externalServicesOptions,
        ILogger<MapApiController> logger)
    {
        _repository = repository;
        _routingService = routingService;
        _geocodingProxyService = geocodingProxyService;
        _tileProxyService = tileProxyService;
        _mapOptions = mapOptions.Value;
        _externalServicesOptions = externalServicesOptions.Value;
        _logger = logger;
    }

    [HttpGet("map/config")]
    public async Task<IActionResult> GetMapConfig(CancellationToken cancellationToken)
    {
        try
        {
            var markerTypes = await _repository.GetMarkerTypesAsync(cancellationToken);

            return Ok(new
            {
                tileUrlTemplate = _mapOptions.TileUrlTemplate,
                attribution = _mapOptions.Attribution,
                clientLibrary = _mapOptions.ClientLibrary,
                defaultView = _mapOptions.DefaultView,
                bounds = _mapOptions.Bounds,
                searchCountryCodes = _mapOptions.SearchCountryCodes,
                dataProvider = _externalServicesOptions.DataProvider,
                routingProvider = _externalServicesOptions.RoutingProvider,
                tileProvider = _externalServicesOptions.TileProvider,
                overpassMaxBboxArea = _externalServicesOptions.OverpassMaxBboxArea,
                markerTypes
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load map config.");
            return Problem(title: "Failed to load map configuration.", statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpGet("markers")]
    public async Task<IActionResult> GetMarkers(
        [FromQuery] double? west,
        [FromQuery] double? south,
        [FromQuery] double? east,
        [FromQuery] double? north,
        [FromQuery] string[]? types,
        [FromQuery(Name = "q")] string? searchText,
        CancellationToken cancellationToken)
    {
        try
        {
            var query = MapQueryParameters.Create(west, south, east, north, types, searchText, null, null, null);
            var geoJson = await _repository.GetMarkersGeoJsonAsync(query, cancellationToken);
            return Content(geoJson, "application/geo+json");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load markers.");
            return Problem(title: "Failed to load markers.", statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpGet("routes")]
    public async Task<IActionResult> GetRoutes(
        [FromQuery] double? west,
        [FromQuery] double? south,
        [FromQuery] double? east,
        [FromQuery] double? north,
        [FromQuery] Guid? markerId,
        [FromQuery] Guid? fromId,
        [FromQuery] Guid? toId,
        CancellationToken cancellationToken)
    {
        try
        {
            var query = MapQueryParameters.Create(west, south, east, north, null, null, markerId, fromId, toId);
            var geoJson = await _repository.GetRoutesGeoJsonAsync(query, cancellationToken);
            return Content(geoJson, "application/geo+json");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load routes.");
            return Problem(title: "Failed to load routes.", statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("route/calculate")]
    public async Task<IActionResult> CalculateRoute([FromBody] RouteRequest request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Route request is required."
            });
        }

        try
        {
            if (request.FromMarkerId.HasValue && request.ToMarkerId.HasValue)
            {
                if (request.FromMarkerId == request.ToMarkerId)
                {
                    return BadRequest(new ProblemDetails
                    {
                        Title = "Choose two different markers."
                    });
                }

                var storedRoute = await _repository.FindStoredRouteAsync(
                    request.FromMarkerId.Value,
                    request.ToMarkerId.Value,
                    cancellationToken);

                if (!string.IsNullOrWhiteSpace(storedRoute))
                {
                    return Content(storedRoute, "application/json");
                }
            }

            var fromCoordinate = await ResolveCoordinateAsync(request.FromMarkerId, request.From, cancellationToken);
            var toCoordinate = await ResolveCoordinateAsync(request.ToMarkerId, request.To, cancellationToken);

            if (fromCoordinate is null || toCoordinate is null)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Both route endpoints must be provided as marker IDs or coordinates."
                });
            }

            var routeJson = await _routingService.CalculateRouteGeoJsonAsync(
                fromCoordinate,
                toCoordinate,
                request.Profile,
                cancellationToken);

            return Content(routeJson, "application/json");
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Title = ex.Message
            });
        }
        catch (ExternalServiceException ex)
        {
            _logger.LogWarning(ex, "Routing service failed.");
            return Problem(title: ex.Message, statusCode: StatusCodes.Status502BadGateway);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to calculate route.");
            return Problem(title: "Failed to calculate route.", statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery(Name = "q")] string? query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Content("[]", "application/json");
        }

        try
        {
            var json = await _geocodingProxyService.SearchAsync(query, _mapOptions.SearchCountryCodes, cancellationToken);
            return Content(json, "application/json");
        }
        catch (ExternalServiceException ex)
        {
            _logger.LogWarning(ex, "Search service failed.");
            return Problem(title: ex.Message, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("reverse-geocode")]
    public async Task<IActionResult> ReverseGeocode([FromQuery] double lat, [FromQuery] double lon, CancellationToken cancellationToken)
    {
        try
        {
            var json = await _geocodingProxyService.ReverseAsync(lat, lon, cancellationToken);
            return Content(json, "application/json");
        }
        catch (ExternalServiceException ex)
        {
            _logger.LogWarning(ex, "Reverse geocoding failed.");
            return Problem(title: ex.Message, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("/tiles/{z:int}/{x:int}/{y:int}.png")]
    public async Task<IActionResult> GetTile(int z, int x, int y, CancellationToken cancellationToken)
    {
        try
        {
            var tile = await _tileProxyService.GetTileAsync(z, x, y, cancellationToken);
            Response.Headers.CacheControl = "public,max-age=86400";
            return File(tile.Content, tile.ContentType);
        }
        catch (ExternalServiceException ex)
        {
            _logger.LogWarning(ex, "Tile proxy failed for {Z}/{X}/{Y}.", z, x, y);
            return Problem(title: ex.Message, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private async Task<CoordinatePair?> ResolveCoordinateAsync(Guid? markerId, CoordinateRequest? coordinate, CancellationToken cancellationToken)
    {
        if (markerId.HasValue)
        {
            var markerCoordinate = await _repository.GetMarkerCoordinateAsync(markerId.Value, cancellationToken);
            return markerCoordinate ?? throw new KeyNotFoundException($"Marker '{markerId}' was not found.");
        }

        if (coordinate is null)
        {
            return null;
        }

        return new CoordinatePair(
            coordinate.Lat,
            coordinate.Lon,
            coordinate.Label ?? FormattableString.Invariant($"{coordinate.Lat:F5}, {coordinate.Lon:F5}"));
    }
}
