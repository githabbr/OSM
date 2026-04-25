INSERT INTO marker_types (id, slug, display_name, color, icon_name)
VALUES
    (1, 'hub', 'Hub', '#0f766e', 'hub'),
    (2, 'warehouse', 'Warehouse', '#b45309', 'warehouse'),
    (3, 'customer', 'Customer Site', '#7c3aed', 'customer')
ON CONFLICT (slug) DO NOTHING;

INSERT INTO markers (id, name, description, marker_type_id, geom)
VALUES
    ('11111111-1111-1111-1111-111111111111', 'Berlin Hub', 'Primary operations hub in Germany.', 1, ST_SetSRID(ST_MakePoint(13.4050, 52.5200), 4326)),
    ('22222222-2222-2222-2222-222222222222', 'Amsterdam Warehouse', 'Northern warehouse for Netherlands and Belgium.', 2, ST_SetSRID(ST_MakePoint(4.9041, 52.3676), 4326)),
    ('33333333-3333-3333-3333-333333333333', 'Brussels Customer Cluster', 'Representative customer cluster in Belgium.', 3, ST_SetSRID(ST_MakePoint(4.3517, 50.8503), 4326)),
    ('44444444-4444-4444-4444-444444444444', 'Paris Warehouse', 'Distribution point for France.', 2, ST_SetSRID(ST_MakePoint(2.3522, 48.8566), 4326)),
    ('55555555-5555-5555-5555-555555555555', 'Zurich Hub', 'Swiss routing hub.', 1, ST_SetSRID(ST_MakePoint(8.5417, 47.3769), 4326)),
    ('66666666-6666-6666-6666-666666666666', 'Vienna Customer Cluster', 'Austrian service area.', 3, ST_SetSRID(ST_MakePoint(16.3738, 48.2082), 4326))
ON CONFLICT (id) DO NOTHING;

INSERT INTO stored_routes (id, name, description, from_marker_id, to_marker_id, mode, distance_meters, duration_seconds, geom)
VALUES
    (
        'aaaaaaa1-aaaa-aaaa-aaaa-aaaaaaaaaaa1',
        'Berlin to Amsterdam',
        'Sample stored route used before the dynamic routing fallback.',
        '11111111-1111-1111-1111-111111111111',
        '22222222-2222-2222-2222-222222222222',
        'car',
        657000,
        24300,
        ST_GeomFromText('LINESTRING(13.4050 52.5200, 9.9937 53.5511, 6.9603 50.9375, 4.9041 52.3676)', 4326)
    ),
    (
        'aaaaaaa2-aaaa-aaaa-aaaa-aaaaaaaaaaa2',
        'Brussels to Paris',
        'Sample stored route between Belgium and France.',
        '33333333-3333-3333-3333-333333333333',
        '44444444-4444-4444-4444-444444444444',
        'car',
        313000,
        12900,
        ST_GeomFromText('LINESTRING(4.3517 50.8503, 3.0573 50.6292, 2.3522 48.8566)', 4326)
    ),
    (
        'aaaaaaa3-aaaa-aaaa-aaaa-aaaaaaaaaaa3',
        'Zurich to Vienna',
        'Sample stored route for Alpine operations.',
        '55555555-5555-5555-5555-555555555555',
        '66666666-6666-6666-6666-666666666666',
        'car',
        750000,
        28800,
        ST_GeomFromText('LINESTRING(8.5417 47.3769, 11.4041 47.2692, 13.04399 47.80949, 16.3738 48.2082)', 4326)
    )
ON CONFLICT (id) DO NOTHING;
