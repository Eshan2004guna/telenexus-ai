import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { Activity, CalendarClock, CheckCircle2, Database, MonitorCog, Play, RefreshCw, RotateCcw, Settings, ShieldCheck, Square, UserRound } from "lucide-react";
import { useAuth } from "../auth/AuthContext";
import { ROLE_LABELS } from "../types/auth";
import { landingOptions } from "../settings/preferencesStore";
import type { LandingPath } from "../settings/preferencesStore";
import { useWorkspacePreferences } from "../settings/useWorkspacePreferences";
import { getSessionInfo, getSystemInfo } from "../services/settingsService";
import { startSimulation, stopSimulation } from "../services/networkMonitoringService";
import type { SessionInfo, SystemInfo } from "../types/settings";
import "../styles/settings.css";

const dateTime = (value: string | null) => value ? new Date(value).toLocaleString("en-GB", { timeZone: "Asia/Colombo" }) + " SLST" : "—";
const number = (value: number) => value.toLocaleString("en-GB", { maximumFractionDigits: 2 });
const active = (value: boolean) => value ? "Enabled" : "Disabled";

function Info({ label, value }: { label: string; value: string | number }) {
  return <div className="st-info"><dt>{label}</dt><dd>{value}</dd></div>;
}
function Toggle({ title, detail, checked, onChange }: { title: string; detail: string; checked: boolean; onChange: (checked: boolean) => void }) {
  return <label className="st-toggle-row"><span><strong>{title}</strong><small>{detail}</small></span>
    <input type="checkbox" className="st-switch" checked={checked} onChange={event => onChange(event.target.checked)} />
  </label>;
}

function PreferencesPanel() {
  const { preferences, update, reset, persistenceAvailable } = useWorkspacePreferences();
  return <article className="st-panel">
    <header className="st-panel-head"><div className="st-panel-heading"><MonitorCog size={20} /><div><h2>Workspace preferences</h2><p>Apply immediately and remember on this browser for your account.</p></div></div>
      <button className="st-button" type="button" onClick={reset}><RotateCcw size={15} /> Reset defaults</button></header>
    <div className="st-preference-grid">
      <label className="st-field">Default landing page
        <select value={preferences.landingPath} onChange={e => update({ landingPath: e.target.value as LandingPath })}>
          {landingOptions.map(o => <option key={o.path} value={o.path}>{o.label}</option>)}</select>
        <small>Used when signing in without a requested page or opening the workspace root.</small>
      </label>
      <label className="st-field">Default report interval
        <select value={preferences.reportHours} onChange={e => update({ reportHours: Number(e.target.value) as 1 | 6 | 24 })}>
          <option value={1}>Last hour</option><option value={6}>Last 6 hours</option><option value={24}>Last 24 hours</option>
        </select><small>Initial interval on Reports &amp; Analytics.</small>
      </label>
    </div>
    <Toggle title="Collapse desktop navigation" detail="Use the compact icon-only sidebar." checked={preferences.sidebarCollapsed} onChange={sidebarCollapsed => update({ sidebarCollapsed })} />
    <Toggle title="Reduce motion" detail="Disable workspace transitions and animations; system reduced-motion preferences are also respected." checked={preferences.reducedMotion} onChange={reducedMotion => update({ reducedMotion })} />
    <div className={`st-save ${persistenceAvailable ? "" : "warning"}`} role="status">
      {persistenceAvailable ? <><CheckCircle2 size={15} /> Preferences apply automatically and are stored locally.</> : "Browser storage is unavailable. Preferences apply in this tab but may not survive a reload."}
    </div>
  </article>;
}

function AccountPanel() {
  const { user } = useAuth();
  const [session, setSession] = useState<SessionInfo | null>(null);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);
  const [version, setVersion] = useState(0);
  useEffect(() => {
    const request = new AbortController();
    getSessionInfo(request.signal).then(result => {
      if (!request.signal.aborted) setSession(result);
    }).catch(err => {
      if (!request.signal.aborted) { setSession(null); setError(err instanceof Error ? err.message : "Session unavailable."); }
    }).finally(() => { if (!request.signal.aborted) setLoading(false); });
    return () => request.abort();
  }, [version]);
  if (!user) return null;
  const initials = user.displayName.trim().split(/\s+/).slice(0, 2).map(part => part[0]).join("").toUpperCase();
  return <article className="st-panel">
    <header className="st-panel-head"><div className="st-panel-heading"><UserRound size={20} /><div><h2>Account &amp; session</h2><p>Your signed-in identity and current session.</p></div></div>
      <button className="st-button" disabled={loading} onClick={() => { setLoading(true); setError(""); setSession(null); setVersion(v => v + 1); }}><RefreshCw size={15} /> Refresh</button></header>
    <div className="st-profile"><div className="st-avatar">{initials || "U"}</div><div><strong>{user.displayName}</strong><span>{user.email}</span><div className="st-role-list">{user.roles.map(r => <span className="st-role" key={r}>{ROLE_LABELS[r]}</span>)}</div></div></div>
    <dl className="st-info-grid">
      <Info label="Last successful sign-in" value={dateTime(user.lastLoginAtUtc)} />
      <Info label="Session created" value={session ? dateTime(session.createdAtUtc) : "—"} />
      <Info label="Session expires" value={session ? dateTime(session.expiresAtUtc) : "—"} />
      <Info label="Access token lifetime (maximum)" value={session ? `${number(session.accessTokenLifetimeMinutes)} min` : "—"} />
    </dl>
    {loading && <p className="st-muted" role="status">Reading session details…</p>}
    {error && <p className="st-alert error" role="alert">{error}</p>}
    <p className="st-muted">Use the account menu to sign out. Account changes and password resets are administered through User Management.</p>
    {user.roles.includes("SystemAdministrator") && <Link className="st-link" to="/users">Open User Management</Link>}
  </article>;
}

function SystemPanel() {
  const [system, setSystem] = useState<SystemInfo | null>(null);
  const [version, setVersion] = useState(0);
  const [loading, setLoading] = useState(true);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState("");
  const [message, setMessage] = useState("");
  const [confirm, setConfirm] = useState<"start" | "stop" | null>(null);
  useEffect(() => {
    const request = new AbortController();
    getSystemInfo(request.signal).then(data => {
      if (!request.signal.aborted) setSystem(data);
    }).catch(err => {
      if (!request.signal.aborted) { setSystem(null); setError(err instanceof Error ? err.message : "System details unavailable."); }
    }).finally(() => { if (!request.signal.aborted) setLoading(false); });
    return () => request.abort();
  }, [version]);

  function refresh() { setLoading(true); setError(""); setVersion(v => v + 1); }
  async function changeSimulation() {
    if (!confirm || pending || loading || !system?.simulation.isAllowed) return;
    const action = confirm;
    setConfirm(null); setPending(true); setError(""); setMessage("");
    try {
      await (action === "start" ? startSimulation() : stopSimulation());
      setMessage(action === "start" ? "Simulation start requested." : "Simulation stop requested. An in-progress generation may finish.");
    } catch { setMessage("Simulation request did not complete successfully. Refreshing the current state."); }
    finally { setPending(false); refresh(); }
  }

  const s = system?.simulation;
  const m = system?.incidentGeneration;
  const h = system?.healthThresholds;
  return <div className="st-system">
    <header className="st-section-heading"><div><h2>System administration</h2><p>Effective environment configuration and administrative simulation controls.</p></div>
      <button className="st-button" type="button" disabled={loading || pending} onClick={refresh}><RefreshCw size={15} /> Refresh diagnostics</button></header>
    {error && <div className="st-alert error" role="alert">{error}</div>}
    {loading && <div className="st-alert" role="status">Reading system configuration…</div>}
    {system && s && m && h && <>
      <div className="st-diagnostics">
        <article className="st-diagnostic"><Database size={21} /><span>Database connectivity</span><strong className={system.databaseConnected ? "st-good" : "st-bad"}>{system.databaseConnected ? "Connected" : "Unavailable"}</strong></article>
        <article className="st-diagnostic"><Settings size={21} /><span>Environment</span><strong>{system.environment}</strong></article>
        <article className="st-diagnostic"><Activity size={21} /><span>Telemetry simulator</span><strong>{s.isRunning ? "Generating" : s.enabled ? "Scheduled" : "Stopped"}</strong></article>
        <article className="st-diagnostic"><ShieldCheck size={21} /><span>Local password sign-in</span><strong>{active(system.localPasswordLoginEnabled)}</strong></article>
      </div>
      <p className="st-muted st-timestamp">Snapshot generated {dateTime(system.generatedAtUtc)}. Status is not a continuous health check.</p>
      <div className="st-two">
        <article className="st-panel">
          <header className="st-panel-head"><div className="st-panel-heading"><Activity size={20} /><div><h2>Telemetry simulation</h2><p>Recorded simulated observations only.</p></div></div><span className="st-role">{s.isAllowed ? "Control allowed" : "Control disabled"}</span></header>
          <dl className="st-info-grid">
            <Info label="Runtime schedule" value={active(s.enabled)} /><Info label="Enabled at startup" value={active(s.configuredEnabled)} />
            <Info label="Generation interval" value={`${s.intervalSeconds} s`} /><Info label="Telemetry retention" value={`${s.retentionDays} days`} />
            <Info label="Maximum towers per run" value={number(s.maxTowersPerRun)} /><Info label="Maximum samples per run" value={number(s.maxTelemetryRowsPerRun)} />
            <Info label="Generated since process startup" value={number(s.generatedTelemetryCount)} /><Info label="Last run" value={dateTime(s.lastRunAtUtc)} />
            <Info label="Next scheduled run" value={dateTime(s.nextRunAtUtc)} />
          </dl>
          {s.hasError && <p className="st-alert warning">The simulator reported an error. An administrator can inspect server logs.</p>}
          <div className="st-actions">
            <button className="st-button primary" disabled={!s.isAllowed || s.enabled || loading || pending} onClick={() => setConfirm("start")}><Play size={15} /> Start simulation</button>
            <button className="st-button danger" disabled={!s.isAllowed || !s.enabled || loading || pending} onClick={() => setConfirm("stop")}><Square size={14} /> Stop simulation</button>
          </div>
          {confirm && <div className="st-confirm"><strong>{confirm === "start" ? "Start scheduled simulation?" : "Stop scheduled simulation?"}</strong>
            <p>{confirm === "start" ? "New simulated telemetry will be generated on the configured schedule." : "Future scheduled runs will stop. Current generation may finish; existing records are preserved."}</p>
            <div className="st-actions"><button className="st-button" onClick={() => setConfirm(null)}>Cancel</button><button className="st-button primary" disabled={pending || loading} onClick={() => void changeSimulation()}>Confirm {confirm}</button></div></div>}
          {message && <p className="st-muted" role="status">{message}</p>}
          <p className="st-muted">Start/stop state is process-local, audited, and returns to startup configuration after restart.</p>
        </article>
        <article className="st-panel">
          <header className="st-panel-head"><div className="st-panel-heading"><CalendarClock size={20} /><div><h2>Incident automation</h2><p>Configuration loaded at server startup.</p></div></div></header>
          <dl className="st-info-grid">
            <Info label="Configured automation" value={active(m.configuredEnabled)} /><Info label="Effective automation" value={active(m.effectiveEnabled)} />
            <Info label="Evaluation interval" value={`${m.intervalSeconds} s`} /><Info label="Recovery hysteresis" value={`${m.recoveryHysteresisMinutes} min`} />
            <Info label="Alert cooldown" value={`${m.alertCooldownMinutes} min`} /><Info label="Access token lifetime (maximum)" value={`${number(system.accessTokenLifetimeMinutes)} min`} />
          </dl>
          <p className="st-muted">Stopping telemetry does not disable the separate incident evaluation worker. Changes to intervals, retention, thresholds or environment must be made in deployment configuration and require a restart.</p>
          <Link className="st-link" to="/incidents">Open incident management</Link>
        </article>
      </div>
      <article className="st-panel">
        <header className="st-panel-head"><div className="st-panel-heading"><ShieldCheck size={20} /><div><h2>Health and operational risk thresholds</h2><p>Read-only effective settings. Risk values trigger on greater/equal thresholds except availability (less/equal).</p></div></div></header>
        <div className="st-table-scroll"><table><thead><tr><th>KPI</th><th>Unit</th><th>Medium</th><th>High</th><th>Critical</th></tr></thead><tbody>
          {system.riskThresholds.map(r => <tr key={r.metric}><td>{r.metric}</td><td>{r.unit}</td><td>{r.medium}</td><td>{r.high}</td><td>{r.critical}</td></tr>)}
        </tbody></table></div>
        <h3>Simulator health thresholds</h3><dl className="st-info-grid st-health">
          <Info label="Degraded latency" value={`${h.degradedLatencyMs} ms`} /><Info label="Degraded packet loss" value={`${h.degradedPacketLossPercent}%`} />
          <Info label="Degraded utilization" value={`${h.degradedNetworkUtilizationPercent}%`} /><Info label="Degraded RSRP" value={`${h.degradedRsrpDbm} dBm`} />
          <Info label="Degraded availability" value={`${h.degradedAvailabilityPercent}%`} /><Info label="Offline availability" value={`${h.offlineAvailabilityPercent}%`} />
          <Info label="Offline packet loss" value={`${h.offlinePacketLossPercent}%`} />
        </dl>
        <p className="st-muted">Only explicitly allowlisted non-secret configuration is displayed; credentials, connection strings, signing keys and raw server errors are never returned by this settings endpoint.</p>
      </article>
    </>}
  </div>;
}

export default function SettingsPage() {
  const { hasRole } = useAuth();
  return <section className="st-page">
    <header className="page-heading"><h1><Settings size={28} /> Settings</h1><p>Personalize your workspace and review configuration.</p></header>
    <div className="st-two"><PreferencesPanel /><AccountPanel /></div>
    {hasRole("SystemAdministrator") && <SystemPanel />}
  </section>;
}
