import { useEffect, useRef, useState } from "react";
import { Link } from "react-router-dom";
import { Activity, ArrowUpRight, BrainCircuit, CalendarClock, ClipboardList, MessageSquare, RadioTower, Send, ShieldCheck, TriangleAlert, Trash2 } from "lucide-react";
import { askCopilot } from "../services/copilotService";
import type { CopilotAnswer } from "../types/copilot";
import "../styles/copilot.css";

const prompts = [
  { question: "How is the network?", icon: Activity, detail: "Fresh tower health and risk overview" },
  { question: "Which towers are highest risk?", icon: RadioTower, detail: "Ranked sites and threshold signals" },
  { question: "Show active incidents", icon: TriangleAlert, detail: "Critical and high-severity cases" },
  { question: "Show work orders", icon: ClipboardList, detail: "Pending and overdue maintenance" },
  { question: "Show forecast status", icon: CalendarClock, detail: "Cached simulated KPI predictions" },
  { question: "Show scenario benchmark", icon: BrainCircuit, detail: "Isolated model evaluation" },
];

const routes = new Set(["/intelligence", "/topology", "/incidents", "/work-orders", "/predictive"]);
const time = (value: string) => new Date(value).toLocaleString("en-GB", { timeZone: "Asia/Colombo" });
type Turn = { id: number; question: string; reply?: CopilotAnswer; error?: string };

export default function CopilotPage() {
  const [draft, setDraft] = useState("");
  const [turns, setTurns] = useState<Turn[]>([]);
  const [busy, setBusy] = useState(false);
  const request = useRef<AbortController | null>(null);
  const counter = useRef(0);
  const latest = useRef<HTMLDivElement>(null);

  useEffect(() => () => request.current?.abort(), []);
  useEffect(() => {
    if (turns.length) latest.current?.scrollIntoView({ block: "nearest", behavior: "auto" });
  }, [turns]);

  async function send(value: string) {
    const question = value.trim();
    if (!question || question.length > 300 || request.current) return;
    const controller = new AbortController();
    request.current = controller;
    const id = ++counter.current;
    setBusy(true);
    setDraft("");
    setTurns(old => [...old.slice(-29), { id, question }]);
    try {
      const reply = await askCopilot(question, controller.signal);
      if (!controller.signal.aborted) setTurns(old => old.map(t => t.id === id ? { ...t, reply } : t));
    } catch (error) {
      if (!controller.signal.aborted) setTurns(old => old.map(t => t.id === id ? {
        ...t, error: error instanceof Error ? error.message : "Unable to answer. Try again.",
      } : t));
    } finally {
      if (request.current === controller) {
        request.current = null;
        if (!controller.signal.aborted) setBusy(false);
      }
    }
  }

  function clear() {
    request.current?.abort();
    request.current = null;
    setBusy(false);
    setTurns([]);
    setDraft("");
  }

  return (
    <section className="cp-page">
      <header className="cp-heading">
        <div className="page-heading">
          <h1><MessageSquare size={29} /> AI Copilot</h1>
          <p>Investigate network conditions using recorded operational evidence.</p>
        </div>
        <button type="button" className="cp-button" onClick={clear} disabled={!turns.length && !draft}>
          <Trash2 size={16} /> Clear conversation
        </button>
      </header>

      <div className="cp-safety">
        <ShieldCheck size={21} />
        <div><strong>Read-only decision support</strong><p>Rule-based assistant · no external AI provider. Each question is independent. Simulation results and suggestions require engineer verification; no network changes are executed.</p></div>
      </div>

      <div className="cp-workspace">
        <article className="cp-conversation">
          <header className="cp-conversation-head">
            <div className="cp-avatar"><BrainCircuit size={22} /></div>
            <div><h2>Network assistant</h2><p>Grounded in TeleNexus APIs</p></div>
          </header>
          <div className="cp-log" role="log" aria-label="Conversation" aria-live="polite">
            {turns.length === 0 && <div className="cp-welcome">
              <div className="cp-avatar large"><BrainCircuit size={34} /></div>
              <h2>What would you like to investigate?</h2>
              <p>Choose a supported question or enter an exact tower code, such as “Explain tower TWR-SIM-KLN-001”.</p>
            </div>}
            {turns.map(turn => <div className="cp-turn" key={turn.id}>
              <div className="cp-question"><span>You</span><p>{turn.question}</p></div>
              <div className="cp-reply">
                <div className="cp-reply-title"><BrainCircuit size={18} /><strong>TeleNexus assistant</strong>
                  {turn.reply && <small>{time(turn.reply.answeredAtUtc)} SLST</small>}
                </div>
                {turn.reply ? <>
                  <p>{turn.reply.answer}</p>
                  {turn.reply.evidence.length > 0 && <div className="cp-evidence">
                    {turn.reply.evidence.map((e, i) => <div className="cp-evidence-card" key={i}>
                      <span>{e.label}</span><strong>{e.value}</strong><p>{e.detail}</p>
                      <small>{e.source}{e.observedAtUtc ? ` · ${time(e.observedAtUtc)} SLST` : ""}</small>
                      {routes.has(e.route) && <Link to={e.route}>Open source <ArrowUpRight size={13} /></Link>}
                    </div>)}
                  </div>}
                  {turn.reply.followUps.length > 0 && <div className="cp-followups">
                    {turn.reply.followUps.slice(0, 8).map(q => <button type="button" key={q} disabled={busy} onClick={() => void send(q)}>{q}</button>)}
                  </div>}
                </> : turn.error ? <div role="alert" className="cp-error">{turn.error} <button type="button" disabled={busy} onClick={() => void send(turn.question)}>Retry</button></div> :
                  <p role="status">Reading network evidence…</p>}
              </div>
            </div>)}
            <div ref={latest} />
          </div>

          <form className="cp-compose" onSubmit={event => { event.preventDefault(); void send(draft); }}>
            <label htmlFor="cp-question">Ask a supported question</label>
            <div className="cp-input-row">
              <input id="cp-question" value={draft} onChange={event => setDraft(event.target.value)}
                maxLength={300} autoComplete="off" placeholder="How is the network?" />
              <button className="cp-button primary" disabled={busy || !draft.trim()} type="submit" aria-label="Send question"><Send size={17} /> Send</button>
            </div>
            <div className="cp-compose-footer"><span>Conversation is kept in memory for this page only.</span><span>{draft.length}/300</span></div>
          </form>
        </article>

        <aside className="cp-sidebar">
          <div className="cp-side-panel">
            <h2>Suggested questions</h2>
            {prompts.map(({ question, icon: Icon, detail }) => <button key={question} type="button" disabled={busy} className="cp-prompt" onClick={() => void send(question)}>
              <Icon size={19} /><span><strong>{question}</strong><small>{detail}</small></span><ArrowUpRight size={14} />
            </button>)}
          </div>
          <div className="cp-side-panel cp-sources">
            <h2>Evidence sources</h2>
            <Link to="/intelligence">Network intelligence <ArrowUpRight size={14} /></Link>
            <Link to="/incidents">Incident management <ArrowUpRight size={14} /></Link>
            <Link to="/work-orders">Work orders <ArrowUpRight size={14} /></Link>
            <Link to="/predictive">Predictive analytics <ArrowUpRight size={14} /></Link>
          </div>
        </aside>
      </div>
    </section>
  );
}
