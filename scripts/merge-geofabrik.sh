#!/usr/bin/env bash
set -euo pipefail

root_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
raw_dir="${root_dir}/data/osm/raw"
output_file="${root_dir}/data/osm/western-europe.osm.pbf"
tmp_history_file="${root_dir}/data/osm/western-europe.history.osh.pbf"

mkdir -p "$(dirname "${output_file}")"

if ! command -v osmium >/dev/null 2>&1; then
  echo "osmium is required to merge extracts. Install osmium-tool first." >&2
  exit 1
fi

osmium merge \
  "${raw_dir}/germany-latest.osm.pbf" \
  "${raw_dir}/austria-latest.osm.pbf" \
  "${raw_dir}/switzerland-latest.osm.pbf" \
  "${raw_dir}/france-latest.osm.pbf" \
  "${raw_dir}/belgium-latest.osm.pbf" \
  "${raw_dir}/netherlands-latest.osm.pbf" \
  -o "${tmp_history_file}" \
  --overwrite

# Border overlaps and slightly different extract timestamps can leave multiple
# versions of the same object in the merged file. Convert that merged history-
# like stream back into a normal snapshot so osm2pgsql can import it.
osmium time-filter \
  "${tmp_history_file}" \
  -o "${output_file}" \
  --overwrite

rm -f "${tmp_history_file}"

echo "Merged and normalized extracts into ${output_file}"
