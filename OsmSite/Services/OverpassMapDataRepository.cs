using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OsmSite.Models;

namespace OsmSite.Services;

public sealed class OverpassMapDataRepository : IMapDataRepository
{
    private const string EmptyFeatureCollection = """{"type":"FeatureCollection","features":[]}""";

    private static readonly OverpassMarkerType[] MarkerTypes =
    [
        new(1, "fuel", "Fuel", "#b45309", "amenity", "fuel"),
        new(2, "charging", "EV Charging", "#047857", "amenity", "charging_station"),
        new(3, "parking", "Parking", "#2563eb", "amenity", "parking"),
        new(4, "hospital", "Hospital", "#dc2626", "amenity", "hospital"),
        new(5, "station", "Railway Station", "#7c3aed", "railway", "station"),
        new(6, "hotel", "Hotel", "#be185d", "tourism", "hotel"),
        new(7, "supermarket", "Supermarket", "#4d7c0f", "shop", "supermarket")
    ];

    private readonly HttpClient _httpClient;
    private readonly ExternalServicesOptions _options;
    private readonly MapOptions _mapOptions;

    public OverpassMapDataRepository(
        HttpClient httpClient,
        IOptions<ExternalServicesOptions> options,
        IOptions<MapOptions> mapOptions)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _mapOptions = mapOptions.Value;
    }

    public async Task<string> GetMarkersGeoJsonAsync(MapQueryParameters query, CancellationToken cancellationToken)
    {
        var bbox = GetBbox(query);

        if (GetArea(bbox) > _options.OverpassMaxBboxArea)
        {
            return EmptyFeatureCollection;
        }

        var selectedTypes = GetSelectedMarkerTypes(query.Types);

        if (selectedTypes.Count == 0)
        {
            return EmptyFeatureCollection;
        }

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["data"] = BuildQuery(bbox, selectedTypes)
        });

        using var response = await _httpClient.PostAsync("interpreter", content, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new ExternalServiceException($"Overpass returned {(int)response.StatusCode} {response.ReasonPhrase}.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var jsonDocument = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (!jsonDocument.RootElement.TryGetProperty("elements", out var elements))
        {
            return EmptyFeatureCollection;
        }

        var features = new List<object>();

        foreach (var element in elements.EnumerateArray())
        {
            var feature = TryCreateFeature(element, query.SearchText);

            if (feature is not null)
            {
                features.Add(feature);
            }
        }

        return JsonSerializer.Serialize(new
        {
            type = "FeatureCollection",
            features
        });
    }

    public Task<string> GetRoutesGeoJsonAsync(MapQueryParameters query, CancellationToken cancellationToken)
    {
        return Task.FromResult(EmptyFeatureCollection);
    }

    public Task<IReadOnlyList<MarkerTypeItem>> GetMarkerTypesAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<MarkerTypeItem> markerTypes = MarkerTypes
            .Select(type => new MarkerTypeItem(type.Id, type.Slug, type.DisplayName, type.Color, null))
            .ToArray();

        return Task.FromResult(markerTypes);
    }

    public Task<string?> FindStoredRouteAsync(Guid fromMarkerId, Guid toMarkerId, CancellationToken cancellationToken)
    {
        return Task.FromResult<string?>(null);
    }

    public Task<CoordinatePair?> GetMarkerCoordinateAsync(Guid markerId, CancellationToken cancellationToken)
    {
        return Task.FromResult<CoordinatePair?>(null);
    }

    private object? TryCreateFeature(JsonElement element, string searchText)
    {
        if (!element.TryGetProperty("tags", out var tags))
        {
            return null;
        }

        var markerType = ResolveMarkerType(tags);

        if (markerType is null)
        {
            return null;
        }

        var coordinate = TryGetCoordinate(element);

        if (coordinate is null)
        {
            return null;
        }

        var name = GetTag(tags, "name") ?? GetTag(tags, "brand") ?? markerType.DisplayName;
        var description = BuildDescription(tags, markerType);

        if (!MatchesSearch(name, description, searchText))
        {
            return null;
        }

        var osmType = element.GetProperty("type").GetString() ?? "osm";
        var osmId = element.GetProperty("id").GetInt64();

        return new
        {
            type = "Feature",
            id = $"{osmType}/{osmId}",
            geometry = new
            {
                type = "Point",
                coordinates = new[] { coordinate.Value.Lon, coordinate.Value.Lat }
            },
            properties = new
            {
                name,
                description,
                markerType = markerType.Slug,
                markerTypeName = markerType.DisplayName,
                color = markerType.Color,
                icon = markerType.IconName,
                source = "overpass",
                osmType,
                osmId
            }
        };
    }

    private static Coordinate? TryGetCoordinate(JsonElement element)
    {
        if (element.TryGetProperty("lat", out var lat) && element.TryGetProperty("lon", out var lon))
        {
            return new Coordinate(lat.GetDouble(), lon.GetDouble());
        }

        if (element.TryGetProperty("center", out var center)
            && center.TryGetProperty("lat", out var centerLat)
            && center.TryGetProperty("lon", out var centerLon))
        {
            return new Coordinate(centerLat.GetDouble(), centerLon.GetDouble());
        }

        return null;
    }

    private static OverpassMarkerType? ResolveMarkerType(JsonElement tags)
    {
        foreach (var markerType in MarkerTypes)
        {
            if (string.Equals(GetTag(tags, markerType.TagKey), markerType.TagValue, StringComparison.OrdinalIgnoreCase))
            {
                return markerType;
            }
        }

        return null;
    }

    private static string? GetTag(JsonElement tags, string key)
    {
        return tags.TryGetProperty(key, out var tag) ? tag.GetString() : null;
    }

    private static string BuildDescription(JsonElement tags, OverpassMarkerType markerType)
    {
        var parts = new List<string> { $"{markerType.TagKey}={markerType.TagValue}" };
        var street = GetTag(tags, "addr:street");
        var houseNumber = GetTag(tags, "addr:housenumber");
        var city = GetTag(tags, "addr:city");

        if (!string.IsNullOrWhiteSpace(street))
        {
            parts.Add(string.IsNullOrWhiteSpace(houseNumber) ? street : $"{street} {houseNumber}");
        }

        if (!string.IsNullOrWhiteSpace(city))
        {
            parts.Add(city);
        }

        return string.Join(", ", parts);
    }

    private static bool MatchesSearch(string name, string description, string searchText)
    {
        return string.IsNullOrWhiteSpace(searchText)
            || name.Contains(searchText, StringComparison.OrdinalIgnoreCase)
            || description.Contains(searchText, StringComparison.OrdinalIgnoreCase);
    }

    private IReadOnlyList<OverpassMarkerType> GetSelectedMarkerTypes(IReadOnlyList<string> selectedSlugs)
    {
        if (selectedSlugs.Count == 0)
        {
            return MarkerTypes;
        }

        var selectedSet = selectedSlugs.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return MarkerTypes.Where(type => selectedSet.Contains(type.Slug)).ToArray();
    }

    private string BuildQuery(Bbox bbox, IReadOnlyList<OverpassMarkerType> selectedTypes)
    {
        var bboxText = string.Create(
            CultureInfo.InvariantCulture,
            $"{bbox.South:G17},{bbox.West:G17},{bbox.North:G17},{bbox.East:G17}");
        var builder = new StringBuilder();
        builder.AppendLine("[out:json][timeout:15];");
        builder.AppendLine("(");

        foreach (var markerType in selectedTypes)
        {
            builder.AppendLine($"  node[\"{markerType.TagKey}\"=\"{markerType.TagValue}\"]({bboxText});");
            builder.AppendLine($"  way[\"{markerType.TagKey}\"=\"{markerType.TagValue}\"]({bboxText});");
            builder.AppendLine($"  relation[\"{markerType.TagKey}\"=\"{markerType.TagValue}\"]({bboxText});");
        }

        builder.AppendLine(");");
        builder.AppendLine("out center 250;");
        return builder.ToString();
    }

    private Bbox GetBbox(MapQueryParameters query)
    {
        return new Bbox(
            query.West ?? _mapOptions.Bounds.West,
            query.South ?? _mapOptions.Bounds.South,
            query.East ?? _mapOptions.Bounds.East,
            query.North ?? _mapOptions.Bounds.North);
    }

    private static double GetArea(Bbox bbox)
    {
        return Math.Abs((bbox.East - bbox.West) * (bbox.North - bbox.South));
    }

    private sealed record OverpassMarkerType(
        int Id,
        string Slug,
        string DisplayName,
        string Color,
        string TagKey,
        string TagValue,
        string? IconName = null);

    private readonly record struct Bbox(double West, double South, double East, double North);

    private readonly record struct Coordinate(double Lat, double Lon);
}
