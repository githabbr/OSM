# Simple Self-Hosted OSM Website

This workspace contains a starter implementation for a backend-first `ASP.NET Core` map application with:

- a simple `Leaflet` frontend
- markers and stored routes served from your backend as `GeoJSON`
- fallback dynamic routing through `GraphHopper`
- address search and reverse geocoding through `Nominatim`
- a self-hosted raster OSM basemap via `overv/openstreetmap-tile-server`

## Project Layout

- `OsmSite/`: ASP.NET Core MVC app, APIs, UI, SQL seed data, and app Dockerfile
- `infra/graphhopper/`: GraphHopper container build and config
- `scripts/`: helper scripts to download and merge Geofabrik extracts
- `docker-compose.yml`: full local stack

## What Is Implemented

- `GET /api/map/config`
- `GET /api/markers?bbox=&types=&q=`
- `GET /api/routes?bbox=&markerId=&fromId=&toId=`
- `POST /api/route/calculate`
- `GET /api/search?q=`
- `GET /api/reverse-geocode?lat=&lon=`
- `GET /tiles/{z}/{x}/{y}.png` tile proxy

The sample database schema includes:

- `marker_types`
- `markers`
- `stored_routes`

The SQL seed inserts example markers in Germany, Netherlands, Belgium, France, Switzerland, and Austria.

## First-Time Setup

1. Download the Geofabrik extracts into `data/osm/raw/`:

```bash
./scripts/download-geofabrik.sh
```

2. Merge them into one regional file:

```bash
./scripts/merge-geofabrik.sh
```

This produces a normalized snapshot file suitable for `osm2pgsql` imports:

```text
data/osm/western-europe.osm.pbf
```

3. Import the raster tile data once before starting the tile server.

The `overv/openstreetmap-tile-server` image expects a one-time `import` step before `run`:
https://github.com/Overv/openstreetmap-tile-server

```bash
docker compose run --rm tiles-import
```

4. Start the full stack:

```bash
docker compose up --build
```

5. Open the app:

```text
http://localhost:8080
```

## Notes

- `GraphHopper` is built from the official open-source release jar and config example published by the GraphHopper project:
  - https://github.com/graphhopper/graphhopper
  - https://github.com/graphhopper/graphhopper/blob/master/config-example.yml
- The GraphHopper routing API supports `points_encoded=false`, which lets the backend consume route geometry as plain coordinate pairs instead of decoding polylines:
  - https://docs.graphhopper.com/openapi/routing
- `Nominatim` uses the `mediagis/nominatim:5.2` image and proxies `/search` and `/reverse` through the ASP.NET backend:
  - https://github.com/mediagis/nominatim-docker
  - https://nominatim.org/release-docs/latest/api/Search/
  - https://nominatim.org/release-docs/latest/api/Reverse/

## Operational Expectations

- The very first imports for `tiles`, `GraphHopper`, and especially `Nominatim` are heavy and can take a long time.
- This stack is designed as a practical internal starter, not a production-hardened HA deployment.
- The frontend keeps things intentionally simple: colored markers, stored route overlays, dynamic route fallback, search, and reverse geocoding.

## Troubleshooting

- If the `tiles` container exits with `ERROR: role "renderer" does not exist`, the tile server was started with `run` before the one-time import completed. Run the import step above first, then start the stack again.
- If this happened after a partial first start, remove the tile volumes created for the default Compose project name and retry the import:

```bash
docker volume rm osm_osm-tile-db osm_osm-tile-cache
docker compose run --rm tiles-import
docker compose up --build
```

- If the tile import fails with `Input data is not ordered` and a node or way ID `appears more than once`, rebuild `data/osm/western-europe.osm.pbf` with `./scripts/merge-geofabrik.sh`. The merge script now normalizes overlapping country extracts into a single current snapshot before import.

## Local Build

The app targets `.NET 8` and uses `Npgsql` for PostgreSQL access.

When package restore/build works in your environment:

```bash
dotnet restore OsmSite/OsmSite.csproj
dotnet build OsmSite/OsmSite.csproj
```
