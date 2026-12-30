import { useEffect, useRef, useState } from "react";
import { Activity, CalendarRange, ChartColumn, Download, FileText, Printer, RefreshCw, RadioTower, ShieldCheck, TriangleAlert } from "lucide-react";
import { getOperationsReport } from "../services/reportService";
import { useWorkspacePreferences } from "../settings/useWorkspacePreferences";
import { downloadReport } from "../components/reports/reportExport";
import type { CountReport, OperationsReport, ReportKpis, ReportScope } from "../types/reports";
import "../styles/reports.css";

const format = (n: number | null, suffix = "") => n === null ? "—" : `${n.toLocaleString("en-GB", { maximumFractionDigits: 2 })}${suffix}`;
const dateTime = (s: string) => new Date(s).toLocaleString("en-GB", { timeZone: "Asia/Colombo" });
const localInput = (date: Date) => new Date(date.getTime() + 330 * 60_000).toISOString().slice(0, 16);
const toUtc = (value: string) => new Date(`${value}:00+05:30`).toISOString();
const range = (hours: number) => {
  const now = new Date();
  return { from: localInput(new Date(now.getTime() - hours * 3600_000)), to: localInput(now) };
};

function CountBars({ rows }: { rows: CountReport[] }) {
  const total = rows.reduce((sum, item) => sum + item.count, 0);
  if (!total) return <p className="rp-empty">No matching records.</p>;
  return <div className="rp-count-bars">{rows.map(row => <div key={row.label}>
    <div><span>{row.label}</span><strong>{row.count}</strong></div>
    <div className="rp-track"><i style={{ width: `${row.count / total * 100}%` }} className={`rp-tone-${row.label.toLowerCase()}`} /></div>
  </div>)}</div>;
}

type Metric = "averageAvailability" | "averageLatency" | "averagePacketLoss" | "averageUtilization" | "averageDownload";
const metrics: { key: Metric; name: string; unit: string }[] = [
  { key: "averageAvailability", name: "Availability", unit: "%" },
  { key: "averageLatency", name: "Latency", unit: "ms" },
  { key: "averagePacketLoss", name: "Packet loss", unit: "%" },
  { key: "averageUtilization", name: "Utilization", unit: "%" },
  { key: "averageDownload", name: "Download", unit: "Mbps" },
];

function Trend({ report }: { report: OperationsReport }) {
  const [key, setKey] = useState<Metric>("averageAvailability");
  const metric = metrics.find(m => m.key === key)!;
  const maximum = key === "averageAvailability" || key === "averagePacketLoss" || key === "averageUtilization"
    ? 100 : Math.max(1, ...report.trend.map(t => t.kpis[key] ?? 0));
  return <article className="rp-panel">
    <header className="rp-panel-head"><div><h2>Performance over time</h2><p>Sample-weighted means · empty intervals remain missing.</p></div>
      <select aria-label="Trend metric" value={key} onChange={e => setKey(e.target.value as Metric)}>
        {metrics.map(m => <option key={m.key} value={m.key}>{m.name} ({m.unit})</option>)}
      </select>
    </header>
    <div className="rp-chart" role="img" aria-label={`${metric.name} over the selected interval; exact values are in the table below`}>
      <div className="rp-axis"><span>{format(maximum, metric.unit === "%" ? "%" : "")}</span><span>{format(maximum / 2)}</span><span>0</span></div>
      <div className="rp-columns">
        {report.trend.map(t => {
          const value = t.kpis[key];
          return <div className="rp-column" key={t.fromUtc} title={`${dateTime(t.fromUtc)} – ${dateTime(t.toUtc)} SLST: ${value === null ? "No valid data" : format(value) + " " + metric.unit}`}>
            {value === null ? <i className="rp-no-data" /> : <i style={{ height: `${Math.max(0, Math.min(100, value / maximum * 100))}%` }} className={value === 0 ? "rp-zero" : ""} />}
          </div>;
        })}
      </div>
    </div>
    <div className="rp-chart-labels"><span>{dateTime(report.scope.fromUtc)} SLST</span><span>{dateTime(report.scope.toUtc)} SLST</span></div>
    <details className="rp-trend-details"><summary>View interval values ({report.trend.length})</summary>
      <div className="rp-table-scroll"><table><thead><tr><th>Interval start (SLST)</th><th>Valid samples</th><th>{metric.name} ({metric.unit})</th></tr></thead>
        <tbody>{report.trend.map(t => <tr key={t.fromUtc}><td>{dateTime(t.fromUtc)}</td><td>{format(t.kpis.validSamples)}</td><td>{format(t.kpis[key])}</td></tr>)}</tbody>
      </table></div>
    </details>
  </article>;
}

function RegionTable({ report }: { report: OperationsReport }) {
  const cells = (k: ReportKpis) => <><td>{format(k.reportingTowers)}</td><td>{format(k.validSamples)}</td>{metrics.map(m => <td key={m.key}>{format(k[m.key])}</td>)}</>;
  return <article className="rp-panel"><h2>Regional performance</h2><p>Only regions with selected observations appear; unobserved regions are not considered healthy.</p>
    {report.regions.length === 0 ? <p className="rp-empty">No regional telemetry for this selection.</p> :
      <div className="rp-table-scroll"><table><thead><tr><th>Region</th><th>Sites</th><th>Valid samples</th>{metrics.map(m => <th key={m.key}>{m.name} ({m.unit})</th>)}</tr></thead>
        <tbody>{report.regions.map(r => <tr key={r.region}><td>{r.region}</td>{cells(r.kpis)}</tr>)}</tbody>
        <tfoot><tr><th>Selected total</th>{cells(report.network)}</tr></tfoot>
      </table></div>}
  </article>;
}

function Result({ r }: { r: OperationsReport }) {
  const k = r.network, i = r.incidents, w = r.workOrders;
  return <div className="rp-result">
    <header className="rp-applied"><FileText size={18} /><div><strong>{r.scope.isSimulated ? "Simulated observations" : "Recorded non-simulated observations"} · {r.scope.region ?? "All regions"}</strong>
      <p>{dateTime(r.scope.fromUtc)} – {dateTime(r.scope.toUtc)} SLST (end exclusive) · Generated {dateTime(r.generatedAtUtc)} SLST</p></div></header>
    <div className="rp-cards">
      {[{ label: "Reporting towers", value: format(k.reportingTowers), sub: `${r.registeredTowers} in current inventory`, icon: RadioTower },
        { label: "Observed availability", value: format(k.averageAvailability, "%"), sub: "Mean, not time-weighted SLA", icon: ShieldCheck },
        { label: "Average latency", value: format(k.averageLatency, " ms"), sub: "Valid observations only", icon: Activity },
        { label: "Incidents opened", value: format(i.opened), sub: `${i.currentlyActive} currently active in cohort`, icon: TriangleAlert }].map(({ label, value, sub, icon: Icon }) =>
        <article className="rp-kpi" key={label}><span>{label}<Icon size={19} /></span><strong>{value}</strong><small>{sub}</small></article>)}
    </div>
    <div className="rp-quality"><span>{format(k.samples)} observed samples</span><span>{format(k.validSamples)} valid</span><span>{format(k.samples - k.validSamples)} excluded</span><span>{format(k.averagePacketLoss, "%")} mean packet loss</span><span>{format(k.averageDownload, " Mbps")} mean download</span></div>
    {k.validSamples === 0 && <div className="rp-notice" role="status">No valid telemetry in this selection. Missing values are shown as —, not zero.</div>}
    <Trend report={r} />
    <RegionTable report={r} />
    <div className="rp-two">
      <article className="rp-panel"><h2>Incident analysis</h2><p>Incidents opened in the selected interval. Status is current at report time.</p>
        <dl className="rp-mini"><div><dt>Opened</dt><dd>{i.opened}</dd></div><div><dt>Currently active</dt><dd>{i.currentlyActive}</dd></div><div><dt>Resolved in interval</dt><dd>{i.resolvedWithinWindow}</dd></div><div><dt>Mean resolution</dt><dd>{format(i.averageResolutionMinutes, " min")}</dd></div></dl>
        <h3>Recorded severity</h3><CountBars rows={i.severity} /><h3>Current status</h3><CountBars rows={i.status} />
      </article>
      <article className="rp-panel"><h2>Maintenance analysis</h2><p>Work orders created in the interval. Source inherits the linked incident.</p>
        <dl className="rp-mini"><div><dt>Created</dt><dd>{w.created}</dd></div><div><dt>Currently pending</dt><dd>{w.currentlyPending}</dd></div><div><dt>Currently overdue</dt><dd>{w.currentlyOverdue}</dd></div><div><dt>Completed in interval</dt><dd>{w.completedWithinWindow}</dd></div><div><dt>Mean completion</dt><dd>{format(w.averageCompletionMinutes, " min")}</dd></div></dl>
        <h3>Current status</h3><CountBars rows={w.status} />
      </article>
    </div>
    <article className="rp-panel"><header className="rp-panel-head"><div><h2>Retrospective operational risk</h2><p>Latest observation per reporting tower within the selected window. Not current status or a failure forecast.</p></div><span className="rp-tag">{r.risk.assessedTowers} assessed · {r.risk.unscoredTowers} unscored</span></header>
      <CountBars rows={r.risk.levels} />
      {r.risk.highestRisk.length > 0 && <div className="rp-table-scroll"><table><thead><tr><th>Tower</th><th>Region</th><th>Observed (SLST)</th><th>Risk level</th><th>Index / 100</th></tr></thead><tbody>
        {r.risk.highestRisk.map(t => <tr key={t.towerCode}><td><strong>{t.towerName}</strong><small>{t.towerCode}</small></td><td>{t.region}</td><td>{dateTime(t.observedAtUtc)}</td><td><span className={`rp-risk rp-tone-${t.riskLevel.toLowerCase()}`}>{t.riskLevel}</span></td><td>{format(t.riskScore)}</td></tr>)}
      </tbody></table></div>}
    </article>
    <footer className="rp-method">Method: equal sample-weighted means over valid rows, not time-weighted or SLA estimates. Current inventory and workflow status may change after the interval. Resolution and completion means include only cohort records finishing within the interval. Report queries are read-only; each source is reported separately. Operational risk indices are explainable decision support, not calibrated failure probabilities.</footer>
  </div>;
}

export default function ReportsPage() {
  const { preferences } = useWorkspacePreferences();
  const [initial] = useState(() => range(preferences.reportHours));
  const [from, setFrom] = useState(initial.from);
  const [to, setTo] = useState(initial.to);
  const [region, setRegion] = useState("");
  const [simulated, setSimulated] = useState(true);
  const [report, setReport] = useState<OperationsReport | null>(null);
  const [regions, setRegions] = useState<string[]>([]);
  const [busy, setBusy] = useState(true);
  const [error, setError] = useState("");
  const controller = useRef<AbortController | null>(null);

  async function load(scope: ReportScope) {
    controller.current?.abort();
    const request = new AbortController();
    controller.current = request;
    try {
      const result = await getOperationsReport(scope, request.signal);
      if (!request.signal.aborted) { setReport(result); setRegions(result.availableRegions); }
    } catch (err) {
      if (!request.signal.aborted) setError(err instanceof Error ? err.message : "Unable to generate report.");
    } finally {
      if (controller.current === request && !request.signal.aborted) {
        controller.current = null; setBusy(false);
      }
    }
  }

  useEffect(() => {
    const request = new AbortController();
    controller.current = request;
    getOperationsReport({ fromUtc: toUtc(initial.from), toUtc: toUtc(initial.to), region: null, isSimulated: true }, request.signal)
      .then(result => {
        if (!request.signal.aborted) { setReport(result); setRegions(result.availableRegions); }
      })
      .catch(err => {
        if (!request.signal.aborted) setError(err instanceof Error ? err.message : "Unable to generate report.");
      })
      .finally(() => {
        if (controller.current === request && !request.signal.aborted) { controller.current = null; setBusy(false); }
      });
    return () => { request.abort(); controller.current?.abort(); };
  }, [initial]);

  function submit() {
    try {
      const start = toUtc(from), end = toUtc(to);
      const duration = Date.parse(end) - Date.parse(start);
      if (duration <= 0 || duration > 7 * 86400_000) throw new Error("Choose a positive interval of at most seven days.");
      if (Date.parse(end) > Date.now() + 120_000) throw new Error("End time cannot be in the future.");
      setBusy(true); setError(""); setReport(null);
      void load({ fromUtc: start, toUtc: end, region: region || null, isSimulated: simulated });
    } catch (e) { setError(e instanceof Error ? e.message : "Invalid date range."); setReport(null); }
  }

  return <section className="rp-page">
    <header className="rp-heading"><div className="page-heading"><h1><ChartColumn size={28} /> Reports &amp; Analytics</h1><p>Investigate performance, incident and maintenance outcomes across a selected period.</p></div>
      <div className="rp-actions"><button className="rp-button" disabled={!report || busy} onClick={() => report && downloadReport(report)}><Download size={16} /> Export CSV</button>
        <button className="rp-button" disabled={!report || busy} onClick={() => window.print()}><Printer size={16} /> Print / PDF</button></div>
    </header>
    <form className="rp-filters" onSubmit={e => { e.preventDefault(); submit(); }}>
      <div className="rp-panel-head"><strong><CalendarRange size={17} /> Report interval (Sri Lanka time)</strong>
        <div className="rp-presets">{[1,6,24,168].map(h => <button className="rp-button small" type="button" key={h} disabled={busy} onClick={() => {
          const next = range(h); setFrom(next.from); setTo(next.to);
        }}>{h === 168 ? "7 days" : `${h}h`}</button>)}</div></div>
      <div className="rp-controls"><label>From<input type="datetime-local" required value={from} onChange={e => setFrom(e.target.value)} disabled={busy} /></label>
        <label>To (exclusive)<input type="datetime-local" required value={to} onChange={e => setTo(e.target.value)} disabled={busy} /></label>
        <label>Region<select value={region} onChange={e => setRegion(e.target.value)} disabled={busy}><option value="">All regions</option>{regions.map(r => <option key={r}>{r}</option>)}</select></label>
        <label>Data source<select value={simulated ? "simulation" : "recorded"} onChange={e => setSimulated(e.target.value === "simulation")} disabled={busy}><option value="simulation">Simulated</option><option value="recorded">Non-simulated</option></select></label>
        <button className="rp-button primary" type="submit" disabled={busy}><RefreshCw size={16} /> {busy ? "Generating…" : "Generate report"}</button>
      </div>
    </form>
    {error && <div className="rp-notice error" role="alert">{error}</div>}
    {busy && <div className="rp-notice" role="status">Reading and aggregating selected records…</div>}
    {report && <Result r={report} />}
  </section>;
}
