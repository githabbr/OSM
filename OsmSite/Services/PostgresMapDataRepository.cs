using Npgsql;
using NpgsqlTypes;
using OsmSite.Models;

namespace OsmSite.Services;

public sealed class PostgresMapDataRepository : IMapDataRepository
{
    private const string EmptyFeatureCollection = """{"type":"FeatureCollection","features":[]}""";

    private readonly NpgsqlDataSource _dataSource;

    public PostgresMapDataRepository(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<string> GetMarkersGeoJsonAsync(MapQueryParameters query, CancellationToken cancellationToken)
    {
        const string sql = """
            with filtered as (
                select
                    m.id,
                    m.name,
                    m.description,
                    m.geom,
                    mt.slug,
                    mt.display_name,
                    mt.color,
                    mt.icon_name
                from markers m
                join marker_types mt on mt.id = m.marker_type_id
                where
                    (
                        @west is null or @south is null or @east is null or @north is null
                        or ST_Intersects(m.geom, ST_MakeEnvelope(@west, @south, @east, @north, 4326))
                    )
                    and (
                        cardinality(@types) = 0
                        or mt.slug = any(@types)
                    )
                    and (
                        @search_text = ''
                        or m.name ilike @search_pattern
                        or coalesce(m.description, '') ilike @search_pattern
                    )
            )
            select jsonb_build_object(
                'type', 'FeatureCollection',
                'features', coalesce(
                    jsonb_agg(
                        jsonb_build_object(
                            'type', 'Feature',
                            'id', id,
                            'geometry', ST_AsGeoJSON(geom)::jsonb,
                            'properties', jsonb_build_object(
                                'name', name,
                                'description', coalesce(description, ''),
                                'markerType', slug,
                                'markerTypeName', display_name,
                                'color', color,
                                'icon', icon_name
                            )
                        )
                        order by name
                    ),
                    '[]'::jsonb
                )
            )::text
            from filtered;
            """;

        await using var command = _dataSource.CreateCommand(sql);
        AddCommonSpatialParameters(command, query);
        return await ExecuteScalarJsonAsync(command, cancellationToken);
    }

    public async Task<string> GetRoutesGeoJsonAsync(MapQueryParameters query, CancellationToken cancellationToken)
    {
        const string sql = """
            with filtered as (
                select
                    r.id,
                    r.name,
                    r.description,
                    r.geom,
                    r.mode,
                    r.distance_meters,
                    r.duration_seconds,
                    r.from_marker_id,
                    r.to_marker_id,
                    fm.name as from_marker_name,
                    tm.name as to_marker_name
                from stored_routes r
                join markers fm on fm.id = r.from_marker_id
                join markers tm on tm.id = r.to_marker_id
                where
                    (
                        @west is null or @south is null or @east is null or @north is null
                        or ST_Intersects(r.geom, ST_MakeEnvelope(@west, @south, @east, @north, 4326))
                    )
                    and (
                        @marker_id is null
                        or r.from_marker_id = @marker_id
                        or r.to_marker_id = @marker_id
                    )
                    and (
                        (@from_id is null and @to_id is null)
                        or (
                            @from_id is not null
                            and @to_id is not null
                            and (
                                (r.from_marker_id = @from_id and r.to_marker_id = @to_id)
                                or (r.from_marker_id = @to_id and r.to_marker_id = @from_id)
                            )
                        )
                        or (
                            @from_id is not null
                            and @to_id is null
                            and (r.from_marker_id = @from_id or r.to_marker_id = @from_id)
                        )
                        or (
                            @from_id is null
                            and @to_id is not null
                            and (r.from_marker_id = @to_id or r.to_marker_id = @to_id)
                        )
                    )
            )
            select jsonb_build_object(
                'type', 'FeatureCollection',
                'features', coalesce(
                    jsonb_agg(
                        jsonb_build_object(
                            'type', 'Feature',
                            'id', id,
                            'geometry', ST_AsGeoJSON(geom)::jsonb,
                            'properties', jsonb_build_object(
                                'name', name,
                                'description', coalesce(description, ''),
                                'mode', mode,
                                'distanceMeters', distance_meters,
                                'durationSeconds', duration_seconds,
                                'fromMarkerId', from_marker_id,
                                'toMarkerId', to_marker_id,
                                'fromMarkerName', from_marker_name,
                                'toMarkerName', to_marker_name,
                                'source', 'stored'
                            )
                        )
                        order by name
                    ),
                    '[]'::jsonb
                )
            )::text
            from filtered;
            """;

        await using var command = _dataSource.CreateCommand(sql);
        AddCommonSpatialParameters(command, query);
        AddNullableGuid(command, "marker_id", query.MarkerId);
        AddNullableGuid(command, "from_id", query.FromId);
        AddNullableGuid(command, "to_id", query.ToId);
        return await ExecuteScalarJsonAsync(command, cancellationToken);
    }

    public async Task<IReadOnlyList<MarkerTypeItem>> GetMarkerTypesAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            select id, slug, display_name, color, icon_name
            from marker_types
            order by display_name;
            """;

        await using var command = _dataSource.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var markerTypes = new List<MarkerTypeItem>();

        while (await reader.ReadAsync(cancellationToken))
        {
            markerTypes.Add(new MarkerTypeItem(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4)));
        }

        return markerTypes;
    }

    public async Task<string?> FindStoredRouteAsync(Guid fromMarkerId, Guid toMarkerId, CancellationToken cancellationToken)
    {
        const string sql = """
            select jsonb_build_object(
                'source', 'stored',
                'route', jsonb_build_object(
                    'type', 'Feature',
                    'id', id,
                    'geometry', ST_AsGeoJSON(
                        case
                            when from_marker_id = @from_id and to_marker_id = @to_id then geom
                            else ST_Reverse(geom)
                        end
                    )::jsonb,
                    'properties', jsonb_build_object(
                        'name', name,
                        'description', coalesce(description, ''),
                        'mode', mode,
                        'distanceMeters', distance_meters,
                        'durationSeconds', duration_seconds,
                        'fromMarkerId', @from_id,
                        'toMarkerId', @to_id,
                        'source', 'stored'
                    )
                )
            )::text
            from stored_routes
            where
                (from_marker_id = @from_id and to_marker_id = @to_id)
                or (from_marker_id = @to_id and to_marker_id = @from_id)
            limit 1;
            """;

        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("from_id", fromMarkerId);
        command.Parameters.AddWithValue("to_id", toMarkerId);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result as string;
    }

    public async Task<CoordinatePair?> GetMarkerCoordinateAsync(Guid markerId, CancellationToken cancellationToken)
    {
        const string sql = """
            select ST_Y(geom), ST_X(geom), name
            from markers
            where id = @marker_id
            limit 1;
            """;

        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("marker_id", markerId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new CoordinatePair(
            reader.GetDouble(0),
            reader.GetDouble(1),
            reader.GetString(2));
    }

    private static void AddCommonSpatialParameters(NpgsqlCommand command, MapQueryParameters query)
    {
        AddNullableDouble(command, "west", query.West);
        AddNullableDouble(command, "south", query.South);
        AddNullableDouble(command, "east", query.East);
        AddNullableDouble(command, "north", query.North);
        command.Parameters.AddWithValue("search_text", query.SearchText);
        command.Parameters.AddWithValue("search_pattern", $"%{query.SearchText}%");

        var typesParameter = command.Parameters.Add("types", NpgsqlDbType.Array | NpgsqlDbType.Text);
        typesParameter.Value = query.Types.Count == 0 ? Array.Empty<string>() : query.Types.ToArray();
    }

    private static void AddNullableDouble(NpgsqlCommand command, string name, double? value)
    {
        var parameter = command.Parameters.Add(name, NpgsqlDbType.Double);
        parameter.Value = value.HasValue ? value.Value : DBNull.Value;
    }

    private static void AddNullableGuid(NpgsqlCommand command, string name, Guid? value)
    {
        var parameter = command.Parameters.Add(name, NpgsqlDbType.Uuid);
        parameter.Value = value.HasValue ? value.Value : DBNull.Value;
    }

    private static async Task<string> ExecuteScalarJsonAsync(NpgsqlCommand command, CancellationToken cancellationToken)
    {
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result as string ?? EmptyFeatureCollection;
    }
}
