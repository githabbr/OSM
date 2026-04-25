namespace OsmSite.Models;

public sealed record MapQueryParameters(
    double? West,
    double? South,
    double? East,
    double? North,
    IReadOnlyList<string> Types,
    string SearchText,
    Guid? MarkerId,
    Guid? FromId,
    Guid? ToId)
{
    public static MapQueryParameters Create(
        double? west,
        double? south,
        double? east,
        double? north,
        string[]? types,
        string? searchText,
        Guid? markerId,
        Guid? fromId,
        Guid? toId)
    {
        var normalizedTypes = types?
            .Where(type => !string.IsNullOrWhiteSpace(type))
            .Select(type => type.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? Array.Empty<string>();

        return new MapQueryParameters(
            west,
            south,
            east,
            north,
            normalizedTypes,
            searchText?.Trim() ?? string.Empty,
            markerId,
            fromId,
            toId);
    }
}
