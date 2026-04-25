using System.Globalization;
using System.Text.Json;
using OsmSite.Models;

namespace OsmSite.Services;

public sealed class RoutingProxyService : IRoutingService
{
    private readonly HttpClient _httpClient;

    public RoutingProxyService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<string> CalculateRouteGeoJsonAsync(
        CoordinatePair from,
        CoordinatePair to,
        string profile,
        CancellationToken cancellationToken)
    {
        var selectedProfile = string.IsNullOrWhiteSpace(profile) ? "car" : profile;
        var routeQuery = $"point={Uri.EscapeDataString($"{from.Lat.ToString("G17", CultureInfo.InvariantCulture)},{from.Lon.ToString("G17", CultureInfo.InvariantCulture)}")}" +
            $"&point={Uri.EscapeDataString($"{to.Lat.ToString("G17", CultureInfo.InvariantCulture)},{to.Lon.ToString("G17", CultureInfo.InvariantCulture)}")}" +
            $"&profile={Uri.EscapeDataString(selectedProfile)}" +
            "&points_encoded=false&instructions=false&calc_points=true";

        using var response = await _httpClient.GetAsync($"route?{routeQuery}", cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new ExternalServiceException($"Routing service returned {(int)response.StatusCode} {response.ReasonPhrase}.");
        }

        await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var jsonDocument = await JsonDocument.ParseAsync(contentStream, cancellationToken: cancellationToken);

        if (!jsonDocument.RootElement.TryGetProperty("paths", out var pathsElement) || pathsElement.GetArrayLength() == 0)
        {
            throw new ExternalServiceException("Routing service did not return a usable route.");
        }

        var path = pathsElement[0];
        var geometry = JsonDocument.Parse(path.GetProperty("points").GetRawText()).RootElement.Clone();
        var distanceMeters = path.GetProperty("distance").GetDouble();
        var durationSeconds = path.GetProperty("time").GetDouble() / 1000d;
        var bbox = path.TryGetProperty("bbox", out var bboxElement)
            ? JsonDocument.Parse(bboxElement.GetRawText()).RootElement.Clone()
            : default;

        var payload = new
        {
            source = "graphhopper",
            route = new
            {
                type = "Feature",
                geometry,
                properties = new
                {
                    source = "graphhopper",
                    profile = selectedProfile,
                    from = from.Label,
                    to = to.Label,
                    distanceMeters,
                    durationSeconds
                }
            },
            bbox
        };

        return JsonSerializer.Serialize(payload);
    }
}
