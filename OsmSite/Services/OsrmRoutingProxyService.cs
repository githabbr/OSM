using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OsmSite.Models;

namespace OsmSite.Services;

public sealed class OsrmRoutingProxyService : IRoutingService
{
    private readonly HttpClient _httpClient;
    private readonly ExternalServicesOptions _options;

    public OsrmRoutingProxyService(HttpClient httpClient, IOptions<ExternalServicesOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<string> CalculateRouteGeoJsonAsync(
        CoordinatePair from,
        CoordinatePair to,
        string profile,
        CancellationToken cancellationToken)
    {
        var selectedProfile = NormalizeProfile(profile);
        var baseUrl = GetBaseUrl(selectedProfile).TrimEnd('/');
        var coordinates = string.Create(
            CultureInfo.InvariantCulture,
            $"{from.Lon:G17},{from.Lat:G17};{to.Lon:G17},{to.Lat:G17}");
        var requestUri = $"{baseUrl}/{selectedProfile}/{coordinates}?overview=full&geometries=geojson&steps=false";

        using var response = await _httpClient.GetAsync(requestUri, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new ExternalServiceException($"OSM.de routing returned {(int)response.StatusCode} {response.ReasonPhrase}.");
        }

        await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var jsonDocument = await JsonDocument.ParseAsync(contentStream, cancellationToken: cancellationToken);
        var root = jsonDocument.RootElement;

        if (!root.TryGetProperty("routes", out var routesElement) || routesElement.GetArrayLength() == 0)
        {
            throw new ExternalServiceException("OSM.de routing did not return a usable route.");
        }

        var route = routesElement[0];
        var geometry = JsonDocument.Parse(route.GetProperty("geometry").GetRawText()).RootElement.Clone();
        var distanceMeters = route.GetProperty("distance").GetDouble();
        var durationSeconds = route.GetProperty("duration").GetDouble();

        var payload = new
        {
            source = "osmde-osrm",
            route = new
            {
                type = "Feature",
                geometry,
                properties = new
                {
                    source = "osmde-osrm",
                    profile = selectedProfile,
                    from = from.Label,
                    to = to.Label,
                    distanceMeters,
                    durationSeconds
                }
            }
        };

        return JsonSerializer.Serialize(payload);
    }

    private string GetBaseUrl(string profile)
    {
        return profile switch
        {
            "bike" => _options.OsrmBikeBaseUrl,
            "foot" => _options.OsrmFootBaseUrl,
            _ => _options.OsrmCarBaseUrl
        };
    }

    private static string NormalizeProfile(string profile)
    {
        return profile.Trim().ToLowerInvariant() switch
        {
            "bike" or "bicycle" or "cycling" => "bike",
            "foot" or "walk" or "walking" => "foot",
            _ => "driving"
        };
    }
}
