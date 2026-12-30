import { useEffect, useRef, useState } from "react";
import { Activity, ChartNoAxesCombined, Clock, FlaskConical, Play, RefreshCw, Target } from "lucide-react";
import { useAuth } from "../auth/AuthContext";
import { getForecastWorkspace, runForecast } from "../services/predictiveAnalyticsService";
import type { ForecastMetrics, ForecastReport, ForecastWorkspace, TowerForecast } from "../types/predictiveAnalytics";
import "../styles/predictive-analytics.css";

const time = (s: string) => new Date(s).toLocaleString("en-GB", { timeZone: "Asia/Colombo" });
const pc = (n: number | null) => n === null ? "N/A" : `${(n * 100).toFixed(1)}%`;
const score = (n: number) => n.toFixed(1);
const fmtError = (e: unknown) => e instanceof Error ? e.message : "Unable to complete model request.";
const metrics: { key: keyof Pick<ForecastMetrics, "accuracy" | "precision" | "recall" | "f1">; label: string }[] = [
  { key: "accuracy", label: "Accuracy" }, { key: "precision", label: "Precision" },
  { key: "recall", label: "Recall" }, { key: "f1", label: "F1 score" },
];

function ModelEvaluation({ model, baseline }: { model: ForecastMetrics; baseline: ForecastMetrics }) {
  return <div className="pa-evaluation">
    <article className="pa-panel"><h2>Holdout model comparison</h2><p>Logistic regression vs. persistence (current high-risk state).</p>
      <div className="pa-legend"><span><i className="pa-model-dot" /> Logistic regression</span><span><i className="pa-baseline-dot" /> Persistence</span></div>
      {metrics.map(m => <div className="pa-metric" key={m.key}>
        <strong>{m.label}</strong>
        {[{ value: model[m.key], cls: "model" }, { value: baseline[m.key], cls: "baseline" }].map(r => (
          <div className="pa-bar-row" key={r.cls}><div className="pa-bar-track"><i className={r.cls} style={{ width: `${(r.value ?? 0) * 100}%` }} /></div><span>{pc(r.value)}</span></div>
        ))}
      </div>)}
    </article>
    <article className="pa-panel"><h2>Confusion matrix</h2><p>Logistic regression · unseen time window</p>
      <div className="pa-confusion"><span>Actual ↓ / predicted →</span><strong>Elevated</strong><strong>Lower</strong>
        <strong>High risk</strong><div className="pa-true"><strong>{model.truePositive}</strong><small>True positive</small></div><div className="pa-false"><strong>{model.falseNegative}</strong><small>False negative</small></div>
        <strong>Not high risk</strong><div className="pa-false"><strong>{model.falsePositive}</strong><small>False positive</small></div><div className="pa-true"><strong>{model.trueNegative}</strong><small>True negative</small></div>
      </div>
      <p className="pa-subnote">A false negative is a high-risk target that the model missed. Precision is undefined if the model predicts no positives.</p>
    </article>
  </div>;
}

function ForecastTable({ report }: { report: ForecastReport }) {
  const [search, setSearch] = useState("");
  const [selection, setSelection] = useState("");
  const [risk, setRisk] = useState("");
  const rows = report.forecasts.filter(f => (!search || `${f.towerCode} ${f.towerName} ${f.region}`.toLowerCase().includes(search.toLowerCase())) && (!risk || f.forecastClass === risk));
  const selected = rows.find(f => f.towerId === selection) ?? rows[0];
  return <article className="pa-panel">
    <div className="pa-title"><div><h2>{report.source === "Scenario" ? "Scenario forecasts" : "Simulated tower forecasts"}</h2><p>Snapshot of latest eligible samples at training time · 60-minute horizon</p></div><span className="pa-pill">{rows.length} sites</span></div>
    <div className="pa-filters"><input aria-label="Search forecasts" placeholder="Search tower or region" value={search} onChange={e => setSearch(e.target.value)} />
      <select aria-label="Forecast class" value={risk} onChange={e => setRisk(e.target.value)}><option value="">All forecasts</option><option>Elevated</option><option>Lower</option></select></div>
    <div className="pa-tower-grid"><div className="pa-table-scroll">
      <table className="pa-table"><thead><tr><th>Site</th><th>Current state</th><th>Model score</th><th>Forecast</th></tr></thead><tbody>
      {rows.map(f => <tr key={f.towerId} className={selected?.towerId === f.towerId ? "selected" : ""}><td><button className="pa-site" onClick={() => setSelection(f.towerId)} aria-pressed={selected?.towerId === f.towerId}>{f.towerName}<small>{f.towerCode} · {f.region}</small></button></td><td>{f.currentlyHighRisk ? "High risk" : "Not high risk"}</td><td><strong>{score(f.score)}</strong>/100</td><td><span className={`pa-class ${f.forecastClass.toLowerCase()}`}>{f.forecastClass}</span></td></tr>)}
      </tbody></table>{rows.length === 0 && <p className="pa-subnote">No eligible fresh forecasts match this view. Retrain after collecting samples.</p>}
    </div>{selected && <ForecastDetail data={selected} />}</div>
  </article>;
}
function ForecastDetail({ data }: { data: TowerForecast }) {
  return <aside className="pa-detail"><h3>{data.towerName}</h3><span>Observed {time(data.observedAtUtc)} SLST</span><strong className="pa-score">{score(data.score)}<small>/100</small></strong><span>Target around {time(data.forecastAtUtc)} SLST</span>
    <h4>Largest model contributions</h4>{data.drivers.map(d => <div className="pa-driver" key={d.feature}><span>{d.feature}</span><strong className={d.contribution > 0 ? "up" : "down"}>{d.contribution >= 0 ? "+" : ""}{d.contribution.toFixed(3)}</strong></div>)}
    <p>Signed contributions to model log-odds, relative to training means. These are not proven causes.</p>
  </aside>;
}

export default function PredictiveAnalyticsPage() {
  const { hasRole } = useAuth();
  const canTrain = hasRole("SystemAdministrator");
  const [workspace, setWorkspace] = useState<ForecastWorkspace | null>(null);
  const [source, setSource] = useState<"Telemetry" | "Scenario">("Telemetry");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [reload, setReload] = useState(0);
  const [clock, setClock] = useState(() => Date.now());
  useEffect(() => {
    const timer = window.setInterval(() => setClock(Date.now()), 30000);
    return () => window.clearInterval(timer);
  }, []);
  const runRef = useRef<AbortController | null>(null);
  const report = source === "Telemetry" ? workspace?.telemetry : workspace?.scenario;
  useEffect(() => {
    const controller = new AbortController();
    getForecastWorkspace(controller.signal).then(result => {
      if (!controller.signal.aborted) setWorkspace(result);
    }).catch(err => { if (!controller.signal.aborted) setError(fmtError(err)); });
    return () => controller.abort();
  }, [reload]);
  useEffect(() => () => runRef.current?.abort(), []);
  const train = async (selected: "Telemetry" | "Scenario") => {
    if (busy || runRef.current || !canTrain) return;
    const controller = new AbortController();
    runRef.current = controller;
    setSource(selected); setBusy(true); setError("");
    try {
      const result = await runForecast(selected, controller.signal);
      if (!controller.signal.aborted) setWorkspace(previous => ({
        telemetry: selected === "Telemetry" ? result : previous?.telemetry ?? null,
        scenario: selected === "Scenario" ? result : previous?.scenario ?? null, isTraining: false,
      }));
    } catch (err) { if (!controller.signal.aborted) setError(fmtError(err)); }
    finally { if (runRef.current === controller) { runRef.current = null; if (!controller.signal.aborted) setBusy(false); } }
  };
  const disabled = busy || !!workspace?.isTraining;
  const expired = report?.status === "Ready" && report.forecasts.length > 0 &&
    report.forecasts.every(f => Date.parse(f.forecastAtUtc) <= clock);
  return <section className="pa-page">
    <div className="pa-title pa-heading"><div className="page-heading"><h1><ChartNoAxesCombined size={26} /> Predictive Analytics</h1><p>Train and evaluate a 60-minute high-risk KPI forecast using historical simulated telemetry.</p></div>
      <button className="pa-button" disabled={busy} onClick={() => { setError(""); setReload(n => n + 1); }}><RefreshCw size={16} /> Refresh results</button></div>
    <div className="pa-note"><Target size={21}/><div><strong>Prediction target: high or critical KPI condition around +60 minutes</strong><p>Logistic regression with a chronological holdout and purged overlapping labels. Scores are uncalibrated; they do not predict verified physical equipment failure.</p></div></div>
    <div className="pa-controls pa-panel"><div className="pa-tabs" aria-label="Dataset"><button className={source === "Telemetry" ? "active" : ""} onClick={() => setSource("Telemetry")} aria-pressed={source === "Telemetry"}><Activity size={16}/> Stored simulation</button><button className={source === "Scenario" ? "active" : ""} onClick={() => setSource("Scenario")} aria-pressed={source === "Scenario"}><FlaskConical size={16}/> Scenario benchmark</button></div>
      {canTrain ? <div className="pa-actions"><button className="pa-button primary" disabled={disabled} onClick={() => void train(source)}><Play size={15}/> {disabled ? "Training…" : source === "Telemetry" ? "Train & forecast" : "Run benchmark"}</button></div> : <span className="pa-subnote">Only administrators can start runs.</span>}
    </div>
    <div className="pa-source"><span>{source === "Telemetry" ? "Uses stored simulated samples only, up to 100 sites × 500 recent samples." : "Deterministic artificial congestion scenarios. No data is written to your operational database."}</span><span>Results cached until another run or server restart.</span></div>
    {error && <div className="pa-message warning" role="alert">{error}</div>}
    {busy && <div className="pa-message" role="status">Building labelled history, fitting model and evaluating holdout…</div>}
    {!report ? <div className="pa-message"><FlaskConical size={30}/><div><strong>{workspace ? "No completed run yet" : "Loading model workspace…"}</strong><p>{source === "Telemetry" ? "Collect several hours of telemetry with varying KPI states, then train. Try the separate scenario benchmark if history is insufficient." : "Run the benchmark to test the complete model workflow with isolated artificial samples."}</p></div></div> : <>
      <div className="pa-kpis">{[
        { label: "Input samples", value: report.sampleCount, note: `${report.sites} eligible sites` },
        { label: "Training examples", value: report.trainingRows, note: `${report.trainingPositive} high-risk targets` },
        { label: "Holdout examples", value: report.testRows, note: `${report.testPositive} high-risk targets` },
        { label: "Purged examples", value: report.purgedRows, note: "Removed to avoid overlap" },
      ].map(k => <div className="pa-kpi" key={k.label}><span>{k.label}</span><strong>{k.value.toLocaleString()}</strong><small>{k.note}</small></div>)}</div>
      <div className="pa-timestamp"><Clock size={14}/> Run snapshot: {time(report.completedAtUtc)} SLST {report.splitUtc && ` · Holdout starts ${time(report.splitUtc)} SLST`}</div>
      {report.status !== "Ready" || !report.modelMetrics || !report.persistenceMetrics ?
        <div className="pa-message warning"><strong>Collecting data</strong><p>{report.message}</p></div> :
        <><ModelEvaluation model={report.modelMetrics} baseline={report.persistenceMetrics}/>{expired && <div className="pa-message warning">All forecast target times have passed. Retrain for a new snapshot.</div>}<ForecastTable key={`${source}-${report.completedAtUtc}`} report={report}/></>}
    </>}
  </section>;
}
