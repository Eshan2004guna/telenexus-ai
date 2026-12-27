import {
  useMemo,
  useRef,
  useState,
} from "react";

import type {
  NetworkLink,
  NetworkNode,
} from "../../types/networkMonitoring";

interface TopologyGraphProps {
  nodes: NetworkNode[];
  links: NetworkLink[];
  selectedNodeId: string | null;
  onSelect: (id: string) => void;
}

interface ViewBox {
  x: number;
  y: number;
  width: number;
  height: number;
}

interface DragState {
  clientX: number;
  clientY: number;
  viewBox: ViewBox;
}

const healthColors = {
  Operational: "#22c55e",
  Degraded: "#f59e0b",
  Offline: "#ef4444",
  Unknown: "#64748b",
};

function normalizeNodes(
  nodes: NetworkNode[],
) {
  if (nodes.length === 0) {
    return [];
  }

  const latitudes = nodes.map(
    (node) => node.latitude,
  );

  const longitudes = nodes.map(
    (node) => node.longitude,
  );

  const minLatitude = Math.min(...latitudes);
  const maxLatitude = Math.max(...latitudes);
  const minLongitude = Math.min(...longitudes);
  const maxLongitude = Math.max(...longitudes);

  const latitudeSpan =
    maxLatitude - minLatitude;

  const longitudeSpan =
    maxLongitude - minLongitude;

  return nodes.map((node) => ({
    node,
    x:
      longitudeSpan === 0
        ? 500
        : 60 +
          ((node.longitude -
            minLongitude) /
            longitudeSpan) *
            880,
    y:
      latitudeSpan === 0
        ? 350
        : 60 +
          ((maxLatitude -
            node.latitude) /
            latitudeSpan) *
            580,
  }));
}

export default function TopologyGraph({
  nodes,
  links,
  selectedNodeId,
  onSelect,
}: TopologyGraphProps) {
  const dragRef = useRef<DragState | null>(null);

  const [viewBox, setViewBox] =
    useState<ViewBox>({
      x: 0,
      y: 0,
      width: 1000,
      height: 700,
    });

  const positionedNodes = useMemo(
    () => normalizeNodes(nodes),
    [nodes],
  );

  const positions = useMemo(
    () =>
      new Map(
        positionedNodes.map(
          ({ node, x, y }) => [
            node.id,
            {
              x,
              y,
            },
          ],
        ),
      ),
    [positionedNodes],
  );

  function handleWheel(
    event: React.WheelEvent<SVGSVGElement>,
  ) {
    event.preventDefault();

    const scale =
      event.deltaY > 0 ? 1.12 : 0.88;

    setViewBox((current) => {
      const width =
        Math.min(
          1800,
          Math.max(
            280,
            current.width * scale,
          ),
        );

      const height =
        width * 0.7;

      return {
        x:
          current.x +
          (current.width - width) / 2,
        y:
          current.y +
          (current.height - height) / 2,
        width,
        height,
      };
    });
  }

  function handlePointerDown(
    event: React.PointerEvent<SVGSVGElement>,
  ) {
    event.currentTarget.setPointerCapture(
      event.pointerId,
    );

    dragRef.current = {
      clientX: event.clientX,
      clientY: event.clientY,
      viewBox,
    };
  }

  function handlePointerMove(
    event: React.PointerEvent<SVGSVGElement>,
  ) {
    const drag = dragRef.current;

    if (!drag) {
      return;
    }

    const rect =
      event.currentTarget.getBoundingClientRect();

    const scaleX =
      drag.viewBox.width / rect.width;

    const scaleY =
      drag.viewBox.height / rect.height;

    setViewBox({
      ...drag.viewBox,
      x:
        drag.viewBox.x -
        (event.clientX - drag.clientX) *
          scaleX,
      y:
        drag.viewBox.y -
        (event.clientY - drag.clientY) *
          scaleY,
    });
  }

  function handlePointerUp(
    event: React.PointerEvent<SVGSVGElement>,
  ) {
    dragRef.current = null;

    event.currentTarget.releasePointerCapture(
      event.pointerId,
    );
  }

  return (
    <div className="topology-graph">
      <svg
        viewBox={`${viewBox.x} ${viewBox.y} ${viewBox.width} ${viewBox.height}`}
        role="img"
        aria-label="Interactive simulated network topology"
        onWheel={handleWheel}
        onPointerDown={handlePointerDown}
        onPointerMove={handlePointerMove}
        onPointerUp={handlePointerUp}
        onPointerCancel={() => {
          dragRef.current = null;
        }}
      >
        <rect
          x={viewBox.x}
          y={viewBox.y}
          width={viewBox.width}
          height={viewBox.height}
          className="topology-background"
        />

        {links.map((link) => {
          const source = positions.get(
            link.sourceNodeId,
          );

          const target = positions.get(
            link.targetNodeId,
          );

          if (!source || !target) {
            return null;
          }

          return (
            <g key={link.id}>
              <line
                x1={source.x}
                y1={source.y}
                x2={target.x}
                y2={target.y}
                className={`topology-link ${link.healthState.toLowerCase()}`}
              />

              <text
                x={(source.x + target.x) / 2}
                y={(source.y + target.y) / 2}
                className="topology-link-label"
              >
                {link.utilizationPercent.toFixed(0)}%
              </text>
            </g>
          );
        })}

        {positionedNodes.map(
          ({ node, x, y }) => (
            <g
              key={node.id}
              className={`topology-node ${
                selectedNodeId === node.id
                  ? "selected"
                  : ""
              }`}
              transform={`translate(${x}, ${y})`}
              onClick={() => onSelect(node.id)}
              role="button"
              tabIndex={0}
              onKeyDown={(event) => {
                if (
                  event.key === "Enter" ||
                  event.key === " "
                ) {
                  event.preventDefault();
                  onSelect(node.id);
                }
              }}
            >
              <circle
                r={
                  selectedNodeId === node.id
                    ? 18
                    : 14
                }
                fill={
                  healthColors[
                    node.healthState
                  ]
                }
              />

              <text
                y={31}
                textAnchor="middle"
              >
                {node.name}
              </text>
            </g>
          ),
        )}
      </svg>

      <span className="topology-hint">
        Drag to pan · Scroll to zoom
      </span>
    </div>
  );
}
