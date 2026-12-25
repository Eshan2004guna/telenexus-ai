import { useEffect, useRef, useState } from "react";
import * as L from "leaflet";

import type { CellTower } from "../../types/cellTower";

import "leaflet/dist/leaflet.css";

interface TowerMapProps {
  towers: CellTower[];
  selectedId: string | null;
  fitKey: number;
  onSelect: (id: string) => void;
}

const statusColors: Record<string, string> = {
  Operational: "#22c55e",
  Degraded: "#f59e0b",
  Offline: "#ef4444",
  Unknown: "#64748b",
};

export default function TowerMap({
  towers,
  selectedId,
  fitKey,
  onSelect,
}: TowerMapProps) {
  const containerRef = useRef<HTMLDivElement>(null);
  const mapRef = useRef<L.Map | null>(null);
  const layerRef = useRef<L.LayerGroup | null>(null);

  const markersRef = useRef(
    new Map<string, L.CircleMarker>(),
  );

  const [tileError, setTileError] = useState(false);

  // Initialize Leaflet map
  useEffect(() => {
    if (!containerRef.current) return;

    const map = L.map(containerRef.current, {
      zoomControl: true,
      scrollWheelZoom: true,
      minZoom: 5,
      maxZoom: 19,
    }).setView([7.8731, 80.7718], 7);

    const tileUrl =
      import.meta.env.VITE_MAP_TILE_URL ||
      "https://tile.openstreetmap.org/{z}/{x}/{y}.png";

    const attribution =
      import.meta.env.VITE_MAP_TILE_ATTRIBUTION ||
      '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors';

    const tileLayer = L.tileLayer(tileUrl, {
      maxZoom: 19,
      attribution,
    });

    tileLayer.on("tileerror", () => {
      setTileError(true);
    });

    tileLayer.addTo(map);

    layerRef.current = L.layerGroup().addTo(map);
    mapRef.current = map;

    const resizeObserver = new ResizeObserver(() => {
      map.invalidateSize({ pan: false });
    });

    resizeObserver.observe(containerRef.current);

    return () => {
      resizeObserver.disconnect();
      map.remove();

      mapRef.current = null;
      layerRef.current = null;
    };
  }, []);

  // Create markers using backend tower data
  useEffect(() => {
    const layer = layerRef.current;
    const markers = markersRef.current;

    if (!layer) return;

    layer.clearLayers();
    markers.clear();

    towers.forEach((tower) => {
      const color =
        statusColors[tower.status] || statusColors.Unknown;

      const marker = L.circleMarker(
        [tower.latitude, tower.longitude],
        {
          radius: 7,
          color: "#ffffff",
          weight: 1.5,
          fillColor: color,
          fillOpacity: 0.95,
        },
      );

      // Use textContent rather than injecting HTML.
      const tooltip = document.createElement("span");

      tooltip.textContent =
        `${tower.name} — ${tower.status}`;

      marker.bindTooltip(tooltip);

      marker.on("click", () => {
        onSelect(tower.id);
      });

      marker.addTo(layer);

      markers.set(tower.id, marker);
    });

    return () => {
      layer.clearLayers();
      markers.clear();
    };
  }, [towers, onSelect]);

  // Zoom to visible tower markers
  useEffect(() => {
    const map = mapRef.current;

    if (!map) return;

    if (towers.length === 0) {
      map.setView([7.8731, 80.7718], 7);
      return;
    }

    const bounds = L.latLngBounds(
      towers.map(
        (tower): L.LatLngTuple => [
          tower.latitude,
          tower.longitude,
        ],
      ),
    );

    map.fitBounds(bounds, {
      padding: [35, 35],
      maxZoom: 11,
    });
  }, [towers, fitKey]);

  // Highlight selected tower
  useEffect(() => {
    const map = mapRef.current;

    markersRef.current.forEach((marker, id) => {
      marker.setRadius(id === selectedId ? 11 : 7);

      marker.setStyle({
        weight: id === selectedId ? 3 : 1.5,
      });
    });

    const selected = towers.find(
      (tower) => tower.id === selectedId,
    );

    if (map && selected) {
      map.panTo([
        selected.latitude,
        selected.longitude,
      ]);
    }
  }, [selectedId, towers]);

  return (
    <div className="tower-map-wrapper">
      {tileError && (
        <div className="map-tile-warning" role="status">
          Some background map tiles could not be loaded.
          Check your internet connection.
        </div>
      )}

      <div
        ref={containerRef}
        className="tower-map-canvas"
        aria-label="Cell tower location map"
      />
    </div>
  );
}