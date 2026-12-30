import { useEffect, useState } from "react";
import { Activity, Brain, CircleAlert, Clock, RadioTower, RefreshCw, ShieldCheck, TriangleAlert } from "lucide-react";
import { Link } from "react-router-dom";
import { getIntelligence, getTowerIntelligence } from "../services/networkIntelligenceService";
import type { IntelligenceSnapshot, RiskLevel, TowerAssessment, TowerIntelligenceDetail } from "../types/networkIntelligence";
import "../styles/network-intelligence.css";

const fmt = (value: number | null) => value === null ? "—" : value.toLocaleString("en-GB", { maximumFractionDigits: 2 });
const time = (value: string) => new Date(value).toLocaleString("en-GB", { timeZone: "Asia/Colombo" });
const errorText = (error: unknown) => error instanceof Error ? error.message : "Unable to load intelligence.";

function RiskBadge({ level }: { level: RiskLevel }) {
  return <span className={`ni-badge ${level.toLowerCase()}`}>{level}</span>;
}

function Detail({ data }: { data: TowerIntelligenceDetail }) {
  const t = data.assessment;
  const anomalous = data.historicalSignals.filter(s => s.isAnomalous).length;
  const maxLatency = Math.max(1, ...data.history.map(s => s.latencyMs));
  return (
    <div className="ni-detail">
      <div className="ni-panel-head">
        <div><h2>{t.towerName}</h2><p>{t.towerCode} · {t.region} · {t.technology}</p></div>
        <RiskBadge level={t.riskLevel} />
      </div>
      <div className="ni-source"><span>{t.isSimulated ? "Simulated telemetry" : "Recorded telemetry"}</span><span>{t.dataQuality} · {time(t.timestampUtc)} SLST</span></div>
      <div className="ni-score">
        <div><span>Health index</span><strong>{fmt(t.healthScore)}<small>{t.healthScore === null ? "" : " / 100"}</small></strong></div>
        <div><span>Operational risk index</span><strong>{fmt(t.riskScore)}<small>{t.riskScore === null ? "" : " / 100"}</small></strong></div>
        {t.healthScore !== null && <div className="ni-meter"><i style={{ width: `${t.healthScore}%` }} /></div>}
      </div>
      <h3>Evidence & suggested actions</h3>
      {t.dataQuality !== "Fresh" ? <p className="ni-muted">A current risk estimate is unavailable. Check telemetry collection before interpreting this site.</p> :
        t.signals.length === 0 ? <p className="ni-good"><ShieldCheck size={17} /> No configured KPI limits breached.</p> :
          <div className="ni-evidence">{t.signals.map(s => (
            <div className="ni-signal" key={s.metric}>
              <div className="ni-signal-heading"><strong>{s.metric}</strong><RiskBadge level={s.severity} /></div>
              {s.unit && <p>Observed {fmt(s.value)} {s.unit} · Limit {fmt(s.threshold)} {s.unit}</p>}
              <p>{s.possibleCause}</p><small>{s.recommendation}</small>
            </div>
          ))}</div>}
      <Link className="ni-link" to="/incidents">Review incident queue →</Link>
      <div className="ni-section">
        <div className="ni-panel-head"><div><h3>Historical anomaly analysis</h3><p>{data.baselineSamples} earlier samples · up to 60 from the previous 24 hours</p></div>
          <span className="ni-count">{data.baselineStatus === "Ready" ? `${anomalous} flagged` : data.baselineStatus}</span>
        </div>
        {data.baselineStatus === "Collecting" && <p className="ni-muted">At least {data.minimumBaselineSamples} earlier samples are needed. Keep the telemetry simulator running.</p>}
        {data.baselineStatus === "Unavailable" && <p className="ni-muted">Fresh, valid telemetry is required for historical anomaly detection.</p>}
        {data.baselineStatus === "Ready" && <div className="ni-baseline-list">{data.historicalSignals.map(s => (
          <div className="ni-baseline" key={s.metric}>
            <div><strong>{s.metric}</strong><small>Current {fmt(s.value)} {s.unit} · Median {fmt(s.median)} {s.unit}</small></div>
            <span className={s.isAnomalous ? "ni-anomaly" : "ni-muted"}>{s.isAnomalous ? "Anomaly" : "Within baseline"}<small>Deviation {fmt(s.robustDeviation)}</small></span>
          </div>
        ))}</div>}
        <div className="ni-trend-label"><span>Latency history (ms)</span><span>Max {fmt(maxLatency)} ms</span></div>
        <div className="ni-trend" aria-label={`Latency history of ${data.history.length} readings, maximum ${fmt(maxLatency)} milliseconds`}>
          {data.history.map(s => <div key={s.id} className="ni-bar" title={`${time(s.timestampUtc)}: ${fmt(s.latencyMs)} ms`} style={{ height: `${Math.max(2, 100 * s.latencyMs / maxLatency)}%` }} />)}
        </div>
        <div className="ni-trend-label"><span>Earliest</span><span>Most recent</span></div>
      </div>
    </div>
  );
}

export default function NetworkIntelligencePage() {
  const [snapshot, setSnapshot] = useState<IntelligenceSnapshot | null>(null);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);
  const [revision, setRevision] = useState(0);
  const [selected, setSelected] = useState("");
  const [search, setSearch] = useState("");
  const [region, setRegion] = useState("");
  const [level, setLevel] = useState("");
  const [source, setSource] = useState("");
  const [detail, setDetail] = useState<TowerIntelligenceDetail | null>(null);
  const [detailError, setDetailError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    getIntelligence(controller.signal).then(data => {
      if (controller.signal.aborted) return;
      setSnapshot(data);
      setSelected(previous => data.towers.some(t => t.towerId === previous) ? previous : data.towers[0]?.towerId ?? "");
      setLoading(false);
    }).catch(err => {
      if (!controller.signal.aborted) { setError(errorText(err)); setLoading(false); }
    });
    return () => controller.abort();
  }, [revision]);
  useEffect(() => {
    if (!selected) return;
    const controller = new AbortController();
    getTowerIntelligence(selected, controller.signal).then(data => {
      if (!controller.signal.aborted) setDetail(data);
    }).catch(err => { if (!controller.signal.aborted) setDetailError(errorText(err)); });
    return () => controller.abort();
  }, [selected, revision]);

  const regions = [...new Set(snapshot?.towers.map(t => t.region) ?? [])].sort();
  const filtered = snapshot?.towers.filter(t =>
    (!region || t.region === region) && (!level || t.riskLevel === level) &&
    (!source || (source === "simulated") === t.isSimulated) &&
    (!search || `${t.towerCode} ${t.towerName} ${t.region}`.toLowerCase().includes(search.trim().toLowerCase()))) ?? [];
  const refresh = () => { setLoading(true); setError(""); setDetail(null); setDetailError(""); setRevision(r => r + 1); };
  const select = (t: TowerAssessment) => {
    if (selected === t.towerId) return;
    setDetail(null); setDetailError(""); setSelected(t.towerId);
  };
  return (
    <section className="ni-page">
      <div className="ni-heading"><div className="page-heading"><h1><Brain size={26} /> AI Network Intelligence</h1><p>Prioritize network risks and investigate unusual telemetry patterns.</p></div>
        <button className="ni-button" onClick={refresh} disabled={loading}><RefreshCw size={16} /> {loading ? "Refreshing…" : "Refresh analysis"}</button>
      </div>
      <div className="ni-notice"><Activity size={20} /><div><strong>Explainable analysis · decision support</strong><p>Operational risk is an index, not a failure probability. Historical anomalies use a robust median/MAD baseline. Suggested causes require engineer verification; no network changes are made automatically.</p></div></div>
      {error && <div className="ni-message" role="alert"><CircleAlert size={18} /> {error} <button className="ni-button" onClick={refresh}>Retry</button></div>}
      {loading && !snapshot && <div className="ni-message" role="status">Analyzing latest telemetry…</div>}
      {snapshot && <>
        <div className="ni-kpis">
          {[
            { label: "Average health", value: fmt(snapshot.averageHealthScore), icon: ShieldCheck, detail: `${snapshot.scoredTowers} fresh scored sites`, color: "green" },
            { label: "Critical risk", value: snapshot.criticalTowers, icon: TriangleAlert, detail: "Risk index ≥ 75", color: "red" },
            { label: "High risk", value: snapshot.highRiskTowers, icon: Activity, detail: "Risk index 50–74", color: "amber" },
            { label: "Reporting towers", value: snapshot.reportingTowers, icon: RadioTower, detail: `${snapshot.reportingTowers - snapshot.scoredTowers} unscored · ${snapshot.staleTowers} stale`, color: "cyan" },
          ].map(item => <article className="ni-kpi" key={item.label}><div><span>{item.label}</span><item.icon size={19} className={item.color} /></div><strong>{item.value}</strong><small>{item.detail}</small></article>)}
        </div>
        <div className="ni-timestamp"><Clock size={14} /> Evaluated {time(snapshot.evaluatedAtUtc)} SLST · {snapshot.reportingTowers > 0 ? `Latest telemetry ${time(snapshot.latestTelemetryAtUtc)} SLST` : "No telemetry received"} </div>
        {snapshot.reportingTowers === 0 ? <div className="ni-message"><RadioTower size={26} /><div><strong>No telemetry yet</strong><p>Generate samples from <Link className="ni-link" to="/topology">Network Topology</Link> and refresh.</p></div></div> :
          <div className="ni-grid">
            <article className="ni-panel ni-queue">
              <div className="ni-panel-head"><div><h2>Risk priority queue</h2><p>Latest KPI assessment, highest risk first</p></div><span className="ni-count">{filtered.length} sites</span></div>
              <div className="ni-filters">
                <input value={search} onChange={e => setSearch(e.target.value)} placeholder="Search tower…" aria-label="Search tower" />
                <select value={region} onChange={e => setRegion(e.target.value)} aria-label="Region"><option value="">All regions</option>{regions.map(r => <option key={r}>{r}</option>)}</select>
                <select value={level} onChange={e => setLevel(e.target.value)} aria-label="Risk level"><option value="">All risks</option>{["Critical", "High", "Medium", "Low", "Unknown"].map(s => <option key={s}>{s}</option>)}</select>
                <select value={source} onChange={e => setSource(e.target.value)} aria-label="Telemetry source"><option value="">All sources</option><option value="simulated">Simulated</option><option value="recorded">Recorded</option></select>
              </div>
              <div className="ni-table-wrap">
                <table className="ni-table"><thead><tr><th>Tower</th><th>Health</th><th>Risk</th></tr></thead>
                  <tbody>{filtered.map(t => <tr key={t.towerId} className={selected === t.towerId ? "selected" : ""}>
                    <td><button className="ni-tower-btn" onClick={() => select(t)} aria-pressed={selected === t.towerId}><strong>{t.towerName}</strong><small>{t.towerCode} · {t.region}</small><small>{t.isSimulated ? "Simulated" : "Recorded"} · {t.dataQuality}</small></button></td>
                    <td><strong>{fmt(t.healthScore)}</strong></td><td><RiskBadge level={t.riskLevel}/><small className="ni-risk-number">{fmt(t.riskScore)}</small></td>
                  </tr>)}</tbody>
                </table>
                {!filtered.length && <p className="ni-muted ni-empty">No matching towers.</p>}
              </div>
            </article>
            <article className="ni-panel" aria-label="Tower analysis">
              {detailError ? <div className="ni-message" role="alert">{detailError}<button onClick={refresh} className="ni-button">Retry</button></div> :
                detail && detail.assessment.towerId === selected ? <Detail data={detail} /> : <div className="ni-message" role="status">Loading tower evidence…</div>}
            </article>
          </div>}
      </>}
    </section>
  );
}
