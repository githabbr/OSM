using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;

namespace OsmSite.Services;

public sealed class GeocodingProxyService
{
    private readonly HttpClient _httpClient;

    public GeocodingProxyService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<string> SearchAsync(string query, IReadOnlyCollection<string> countryCodes, CancellationToken cancellationToken)
    {
        var requestUri = QueryHelpers.AddQueryString("search", new Dictionary<string, string?>
        {
            ["q"] = query,
            ["format"] = "jsonv2",
            ["addressdetails"] = "1",
            ["limit"] = "10",
            ["countrycodes"] = string.Join(',', countryCodes)
        });

        return await SendJsonAsync(requestUri, cancellationToken);
    }

    public async Task<string> ReverseAsync(double lat, double lon, CancellationToken cancellationToken)
    {
        var requestUri = QueryHelpers.AddQueryString("reverse", new Dictionary<string, string?>
        {
            ["lat"] = lat.ToString("G17", CultureInfo.InvariantCulture),
            ["lon"] = lon.ToString("G17", CultureInfo.InvariantCulture),
            ["format"] = "jsonv2",
            ["addressdetails"] = "1"
        });

        return await SendJsonAsync(requestUri, cancellationToken);
    }

    private async Task<string> SendJsonAsync(string requestUri, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.GetAsync(requestUri, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new ExternalServiceException($"Geocoding service returned {(int)response.StatusCode} {response.ReasonPhrase}.");
        }

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}
