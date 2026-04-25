#!/usr/bin/env bash
set -euo pipefail

root_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
target_dir="${root_dir}/data/osm/raw"

mkdir -p "${target_dir}"

base_url="https://download.geofabrik.de/europe"
files=(
  "germany-latest.osm.pbf"
  "austria-latest.osm.pbf"
  "switzerland-latest.osm.pbf"
  "france-latest.osm.pbf"
  "belgium-latest.osm.pbf"
  "netherlands-latest.osm.pbf"
)

for file in "${files[@]}"; do
  echo "Downloading ${file}..."
  curl -fsSL "${base_url}/${file}" -o "${target_dir}/${file}"
done

echo "Downloaded ${#files[@]} extracts into ${target_dir}"
