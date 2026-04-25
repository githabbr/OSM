namespace OsmSite.Services;

public sealed class TileProxyService
{
    private readonly HttpClient _httpClient;

    public TileProxyService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<TileResponse> GetTileAsync(int z, int x, int y, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.GetAsync($"{z}/{x}/{y}.png", cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new ExternalServiceException($"Tile service returned {(int)response.StatusCode} {response.ReasonPhrase}.");
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "image/png";
        return new TileResponse(bytes, contentType);
    }
}

public sealed record TileResponse(byte[] Content, string ContentType);
