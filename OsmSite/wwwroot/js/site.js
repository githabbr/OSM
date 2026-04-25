document.addEventListener("DOMContentLoaded", async () => {
    const mapElement = document.getElementById("map");

    if (!mapElement) {
        return;
    }

    const state = {
        config: null,
        map: null,
        markerLayer: null,
        storedRouteLayer: null,
        activeRouteLayer: null,
        selectedMarker: null,
        routeStartMarker: null,
        markersById: new Map(),
        refreshTimer: null
    };

    const elements = {
        mapStatus: document.getElementById("map-status"),
        filterContainer: document.getElementById("marker-filters"),
        selectedMarkerEmpty: document.getElementById("selected-marker-empty"),
        selectedMarkerDetails: document.getElementById("selected-marker-details"),
        selectedMarkerType: document.getElementById("selected-marker-type"),
        selectedMarkerName: document.getElementById("selected-marker-name"),
        selectedMarkerDescription: document.getElementById("selected-marker-description"),
        routeStartStatus: document.getElementById("route-start-status"),
        routeSummary: document.getElementById("route-summary"),
        reverseGeocodeResult: document.getElementById("reverse-geocode-result"),
        searchForm: document.getElementById("search-form"),
        searchInput: document.getElementById("search-input"),
        searchStatus: document.getElementById("search-status"),
        searchResults: document.getElementById("search-results"),
        refreshMapButton: document.getElementById("refresh-map-button"),
        clearRouteButton: document.getElementById("clear-route-button"),
        setRouteStartButton: document.getElementById("set-route-start-button"),
        routeToSelectedButton: document.getElementById("route-to-selected-button")
    };

    try {
        setStatus("Loading map configuration...");
        state.config = await fetchJson("/api/map/config");
        renderFilters(state.config.markerTypes);
        initializeMap();
        bindUi();
        await refreshVisibleData();
        setStatus("Visible data loaded from the backend.");
    } catch (error) {
        console.error(error);
        setStatus(error.message || "The map could not be initialized.");
    }

    function initializeMap() {
        const { defaultView, bounds, attribution, tileUrlTemplate } = state.config;

        state.map = L.map(mapElement, {
            preferCanvas: true,
            zoomControl: true
        }).setView([defaultView.lat, defaultView.lon], defaultView.zoom);

        state.map.setMaxBounds([
            [bounds.south, bounds.west],
            [bounds.north, bounds.east]
        ]);

        L.tileLayer(tileUrlTemplate, {
            attribution,
            maxZoom: 19
        }).addTo(state.map);

        state.storedRouteLayer = L.geoJSON(null, {
            style: feature => ({
                color: "#4c6b50",
                weight: 4,
                opacity: 0.6,
                dashArray: feature?.properties?.source === "stored" ? "8 8" : null
            })
        }).addTo(state.map);

        state.activeRouteLayer = L.geoJSON(null, {
            style: {
                color: "#af451f",
                weight: 6,
                opacity: 0.95
            }
        }).addTo(state.map);

        state.markerLayer = L.geoJSON(null, {
            pointToLayer: (feature, latlng) => createMarkerLayer(feature, latlng),
            onEachFeature: (feature, layer) => {
                layer.bindPopup(buildMarkerPopup(feature));
                layer.on("click", () => {
                    state.selectedMarker = feature;
                    updateSelectedMarkerPanel();
                });
            }
        }).addTo(state.map);

        state.map.on("moveend", scheduleRefresh);
        state.map.on("click", onMapClick);
    }

    function bindUi() {
        elements.refreshMapButton.addEventListener("click", () => {
            refreshVisibleData().catch(handleUiError);
        });

        elements.clearRouteButton.addEventListener("click", clearActiveRoute);

        elements.setRouteStartButton.addEventListener("click", () => {
            if (!state.selectedMarker) {
                return;
            }

            state.routeStartMarker = state.selectedMarker;
            updateRouteStartStatus();
            updateSelectedMarkerPanel();
        });

        elements.routeToSelectedButton.addEventListener("click", () => {
            if (!state.selectedMarker) {
                return;
            }

            calculateRouteToMarker(state.selectedMarker.id).catch(handleUiError);
        });

        elements.searchForm.addEventListener("submit", async event => {
            event.preventDefault();
            const query = elements.searchInput.value.trim();

            if (!query) {
                elements.searchStatus.textContent = "Enter an address or place name.";
                elements.searchResults.innerHTML = "";
                return;
            }

            try {
                elements.searchStatus.textContent = "Searching...";
                const results = await fetchJson(`/api/search?q=${encodeURIComponent(query)}`);
                renderSearchResults(results);
            } catch (error) {
                handleUiError(error);
            }
        });

        document.addEventListener("change", event => {
            if (!event.target.matches(".marker-filter-input")) {
                return;
            }

            refreshVisibleData().catch(handleUiError);
        });

        document.addEventListener("click", event => {
            const actionButton = event.target.closest("[data-marker-action]");

            if (!actionButton) {
                return;
            }

            const markerId = actionButton.getAttribute("data-marker-id");

            if (!markerId || !state.markersById.has(markerId)) {
                return;
            }

            state.selectedMarker = state.markersById.get(markerId);
            updateSelectedMarkerPanel();

            if (actionButton.getAttribute("data-marker-action") === "set-start") {
                state.routeStartMarker = state.selectedMarker;
                updateRouteStartStatus();
                return;
            }

            if (actionButton.getAttribute("data-marker-action") === "route-to") {
                calculateRouteToMarker(markerId).catch(handleUiError);
                return;
            }

            if (actionButton.getAttribute("data-marker-action") === "show-marker") {
                focusMarker(markerId);
            }
        });
    }

    async function refreshVisibleData() {
        if (!state.map) {
            return;
        }

        const bounds = state.map.getBounds();
        const params = new URLSearchParams({
            west: bounds.getWest().toString(),
            south: bounds.getSouth().toString(),
            east: bounds.getEast().toString(),
            north: bounds.getNorth().toString()
        });

        for (const selectedType of getSelectedTypes()) {
            params.append("types", selectedType);
        }

        setStatus("Refreshing markers and routes for the current viewport...");

        const [markers, storedRoutes] = await Promise.all([
            fetchJson(`/api/markers?${params.toString()}`),
            fetchJson(`/api/routes?${params.toString()}`)
        ]);

        renderMarkers(markers);
        renderStoredRoutes(storedRoutes);
        updateSelectedMarkerPanel();
        updateRouteStartStatus();
        setStatus(`Loaded ${markers.features.length} markers and ${storedRoutes.features.length} stored routes.`);
    }

    function renderMarkers(featureCollection) {
        state.markersById.clear();
        state.markerLayer.clearLayers();

        for (const feature of featureCollection.features ?? []) {
            state.markersById.set(String(feature.id), feature);
        }

        state.markerLayer.addData(featureCollection);
    }

    function renderStoredRoutes(featureCollection) {
        state.storedRouteLayer.clearLayers();
        state.storedRouteLayer.addData(featureCollection);
    }

    function renderFilters(markerTypes) {
        elements.filterContainer.innerHTML = "";

        for (const markerType of markerTypes) {
            const wrapper = document.createElement("label");
            wrapper.className = "filter-chip";
            wrapper.innerHTML = `
                <input class="marker-filter-input" type="checkbox" value="${markerType.slug}" checked />
                <span class="chip-swatch" style="background:${markerType.color}"></span>
                <span>${escapeHtml(markerType.displayName)}</span>
            `;
            elements.filterContainer.appendChild(wrapper);
        }
    }

    function renderSearchResults(results) {
        elements.searchResults.innerHTML = "";

        if (!Array.isArray(results) || results.length === 0) {
            elements.searchStatus.textContent = "No results found in the configured countries.";
            return;
        }

        elements.searchStatus.textContent = `Found ${results.length} result(s).`;

        for (const result of results) {
            const button = document.createElement("button");
            button.type = "button";
            button.className = "search-result-button";
            button.innerHTML = `
                <strong>${escapeHtml(result.display_name)}</strong>
                <small>${escapeHtml(result.type || "location")}</small>
            `;

            button.addEventListener("click", () => {
                const lat = Number(result.lat);
                const lon = Number(result.lon);
                state.map.setView([lat, lon], 12);
            });

            elements.searchResults.appendChild(button);
        }
    }

    function updateSelectedMarkerPanel() {
        const currentId = state.selectedMarker ? String(state.selectedMarker.id) : null;
        const feature = currentId ? state.markersById.get(currentId) : null;

        if (!feature) {
            elements.selectedMarkerEmpty.hidden = false;
            elements.selectedMarkerDetails.hidden = true;
            return;
        }

        const properties = feature.properties || {};
        elements.selectedMarkerEmpty.hidden = true;
        elements.selectedMarkerDetails.hidden = false;
        elements.selectedMarkerType.textContent = properties.markerTypeName || properties.markerType || "Marker";
        elements.selectedMarkerName.textContent = properties.name || "Unnamed marker";
        elements.selectedMarkerDescription.textContent = properties.description || "No description available.";
        elements.routeToSelectedButton.disabled = !state.routeStartMarker || String(state.routeStartMarker.id) === String(feature.id);
    }

    function updateRouteStartStatus() {
        if (!state.routeStartMarker) {
            elements.routeStartStatus.textContent = "No route start selected.";
            return;
        }

        elements.routeStartStatus.textContent = `Route start: ${state.routeStartMarker.properties.name}`;
    }

    async function calculateRouteToMarker(markerId) {
        const targetMarker = state.markersById.get(String(markerId));

        if (!targetMarker) {
            throw new Error("The selected marker is no longer visible in the current viewport.");
        }

        if (!state.routeStartMarker) {
            throw new Error("Choose a route start marker first.");
        }

        if (String(state.routeStartMarker.id) === String(markerId)) {
            throw new Error("Choose a different marker as the route destination.");
        }

        setStatus("Calculating route...");

        const routeResponse = await fetchJson("/api/route/calculate", {
            method: "POST",
            headers: {
                "Content-Type": "application/json"
            },
            body: JSON.stringify({
                fromMarkerId: state.routeStartMarker.id,
                toMarkerId: markerId,
                profile: "car"
            })
        });

        state.activeRouteLayer.clearLayers();
        state.activeRouteLayer.addData(routeResponse.route);

        const bounds = state.activeRouteLayer.getBounds();

        if (bounds.isValid()) {
            state.map.fitBounds(bounds.pad(0.2));
        }

        const props = routeResponse.route.properties || {};
        elements.routeSummary.innerHTML = `
            <div>
                <span class="route-summary-label">Source</span>
                <span class="route-summary-value">${escapeHtml(routeResponse.source || "unknown")}</span>
            </div>
            <div>
                <span class="route-summary-label">Distance</span>
                <span class="route-summary-value">${formatDistance(props.distanceMeters)}</span>
            </div>
            <div>
                <span class="route-summary-label">Duration</span>
                <span class="route-summary-value">${formatDuration(props.durationSeconds)}</span>
            </div>
        `;

        setStatus(`Route calculated via ${routeResponse.source}.`);
    }

    async function onMapClick(event) {
        try {
            elements.reverseGeocodeResult.textContent = "Resolving nearest place...";
            const result = await fetchJson(`/api/reverse-geocode?lat=${event.latlng.lat}&lon=${event.latlng.lng}`);
            elements.reverseGeocodeResult.innerHTML = `
                <strong>${escapeHtml(result.name || result.display_name || "Nearest place")}</strong><br />
                <span class="muted-text">${escapeHtml(result.display_name || "No address found.")}</span>
            `;
        } catch (error) {
            handleUiError(error);
        }
    }

    function clearActiveRoute() {
        state.activeRouteLayer.clearLayers();
        state.routeStartMarker = null;
        elements.routeSummary.innerHTML = `<p class="muted-text">Choose two markers to calculate a route.</p>`;
        updateRouteStartStatus();
        updateSelectedMarkerPanel();
        setStatus("Active route cleared.");
    }

    function getSelectedTypes() {
        return Array.from(document.querySelectorAll(".marker-filter-input:checked")).map(input => input.value);
    }

    function buildMarkerPopup(feature) {
        const properties = feature.properties || {};
        const canRoute = state.routeStartMarker && String(state.routeStartMarker.id) !== String(feature.id);

        return `
            <div class="marker-popup">
                <h3>${escapeHtml(properties.name || "Unnamed marker")}</h3>
                <p>${escapeHtml(properties.markerTypeName || properties.markerType || "Marker")}</p>
                <p>${escapeHtml(properties.description || "No description available.")}</p>
                <div class="popup-actions">
                    <button type="button" data-marker-action="show-marker" data-marker-id="${feature.id}">Focus</button>
                    <button type="button" data-marker-action="set-start" data-marker-id="${feature.id}">Set Start</button>
                    ${canRoute ? `<button type="button" data-marker-action="route-to" data-marker-id="${feature.id}">Route Here</button>` : ""}
                </div>
            </div>
        `;
    }

    function createMarkerLayer(feature, latlng) {
        const color = feature?.properties?.color || "#1d4ed8";

        return L.circleMarker(latlng, {
            radius: 8,
            weight: 2,
            color: "#ffffff",
            fillColor: color,
            fillOpacity: 0.92
        });
    }

    function focusMarker(markerId) {
        const marker = state.markersById.get(String(markerId));

        if (!marker) {
            return;
        }

        const [lon, lat] = marker.geometry.coordinates;
        state.map.flyTo([lat, lon], Math.max(state.map.getZoom(), 9), {
            duration: 0.8
        });
    }

    function scheduleRefresh() {
        clearTimeout(state.refreshTimer);
        state.refreshTimer = window.setTimeout(() => {
            refreshVisibleData().catch(handleUiError);
        }, 180);
    }

    async function fetchJson(url, options) {
        const response = await fetch(url, options);

        if (!response.ok) {
            let message = `${response.status} ${response.statusText}`;

            try {
                const problem = await response.json();
                message = problem.title || message;
            } catch {
            }

            throw new Error(message);
        }

        return response.json();
    }

    function handleUiError(error) {
        console.error(error);
        setStatus(error.message || "Something went wrong while loading map data.");
    }

    function setStatus(message) {
        elements.mapStatus.textContent = message;
    }

    function formatDistance(distanceMeters) {
        if (!distanceMeters && distanceMeters !== 0) {
            return "Unknown";
        }

        return `${(distanceMeters / 1000).toFixed(1)} km`;
    }

    function formatDuration(durationSeconds) {
        if (!durationSeconds && durationSeconds !== 0) {
            return "Unknown";
        }

        const totalMinutes = Math.round(durationSeconds / 60);
        const hours = Math.floor(totalMinutes / 60);
        const minutes = totalMinutes % 60;

        if (hours === 0) {
            return `${minutes} min`;
        }

        return `${hours} h ${minutes} min`;
    }

    function escapeHtml(value) {
        return String(value)
            .replaceAll("&", "&amp;")
            .replaceAll("<", "&lt;")
            .replaceAll(">", "&gt;")
            .replaceAll('"', "&quot;")
            .replaceAll("'", "&#39;");
    }
});
