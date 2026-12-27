import type {
  TowerTelemetry,
} from "../../types/networkMonitoring";

interface HistoryChartProps {
  items: TowerTelemetry[];
  metric:
    | "latencyMs"
    | "packetLossPercent"
    | "networkUtilizationPercent"
    | "availabilityPercent";
  label: string;
  unit: string;
}

export default function HistoryChart({
  items,
  metric,
  label,
  unit,
}: HistoryChartProps) {
  const ordered = [...items].reverse();

  const values = ordered.map(
    (item) => item[metric],
  );

  const minimum =
    values.length === 0
      ? 0
      : Math.min(...values);

  const maximum =
    values.length === 0
      ? 1
      : Math.max(...values);

  const span =
    maximum - minimum || 1;

  const points = values
    .map((value, index) => {
      const x =
        values.length <= 1
          ? 500
          : (index /
              (values.length - 1)) *
            1000;

      const y =
        220 -
        ((value - minimum) / span) *
          180;

      return `${x},${y}`;
    })
    .join(" ");

  return (
    <article className="monitoring-chart">
      <div className="monitoring-chart-heading">
        <div>
          <h3>{label}</h3>
          <p>Latest simulated samples</p>
        </div>

        <strong>
          {values.length === 0
            ? "N/A"
            : `${values[
                values.length - 1
              ].toFixed(2)} ${unit}`}
        </strong>
      </div>

      {values.length === 0 ? (
        <div className="monitoring-chart-empty">
          No telemetry history available.
        </div>
      ) : (
        <svg
          viewBox="0 0 1000 260"
          role="img"
          aria-label={`${label} historical chart`}
        >
          <line
            x1="0"
            y1="220"
            x2="1000"
            y2="220"
            className="chart-axis"
          />

          <polyline
            points={points}
            className="chart-line"
          />

          {values.map((value, index) => {
            const x =
              values.length <= 1
                ? 500
                : (index /
                    (values.length - 1)) *
                  1000;

            const y =
              220 -
              ((value - minimum) / span) *
                180;

            return (
              <circle
                key={`${metric}-${index}`}
                cx={x}
                cy={y}
                r="4"
                className="chart-point"
              />
            );
          })}
        </svg>
      )}
    </article>
  );
}
