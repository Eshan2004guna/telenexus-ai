import type { OperationsReport, ReportKpis } from "../../types/reports";

type Cell = string | number | boolean | null;
// Neutralize spreadsheet formulas in user-controlled text, then CSV-escape.
export function csvCell(value: Cell): string {
  if (value === null) return "";
  let text = String(value);
  if (typeof value === "string" && /^[\s\uFEFF]*[=+\-@\t\r\n]/u.test(text)) text = "'" + text;
  return '"' + text.replaceAll('"', '""') + '"';
}

export function downloadReport(r: OperationsReport) {
  // Flat, rectangular schema; explicit units and data scope on every exported row.
  const rows: Cell[][] = [["Section", "Region or site", "Interval start UTC", "Interval end UTC", "Metric", "Value", "Unit", "Source", "Generated UTC"]];
  const source = r.scope.isSimulated ? "Simulated" : "Recorded non-simulated";
  function add(section: string, item: string, metric: string, value: Cell, unit = "",
    from = r.scope.fromUtc, to = r.scope.toUtc) {
    rows.push([section, item, from, to, metric, value, unit, source, r.generatedAtUtc]);
  }
  const all = r.scope.region ?? "All regions";
  function kpis(section: string, item: string, k: ReportKpis, from?: string, to?: string) {
    add(section, item, "Samples", k.samples, "samples", from, to);
    add(section, item, "Valid samples", k.validSamples, "samples", from, to);
    add(section, item, "Reporting towers", k.reportingTowers, "sites", from, to);
    add(section, item, "Mean observed availability", k.averageAvailability, "%", from, to);
    add(section, item, "Mean latency", k.averageLatency, "ms", from, to);
    add(section, item, "Mean packet loss", k.averagePacketLoss, "%", from, to);
    add(section, item, "Mean utilization", k.averageUtilization, "%", from, to);
    add(section, item, "Mean download", k.averageDownload, "Mbps", from, to);
  }
  add("Network", all, "Registered towers (present inventory)", r.registeredTowers, "sites");
  kpis("Network", all, r.network);
  r.regions.forEach(x => kpis("Regional", x.region, x.kpis));
  r.trend.forEach(x => kpis("Trend", all, x.kpis, x.fromUtc, x.toUtc));
  const i = r.incidents, w = r.workOrders;
  add("Incident cohort", all, "Opened", i.opened);
  add("Incident cohort", all, "Currently active", i.currentlyActive);
  add("Incident cohort", all, "Resolved in interval", i.resolvedWithinWindow);
  add("Incident cohort", all, "Mean resolution minutes within interval", i.averageResolutionMinutes, "min");
  i.severity.forEach(x => add("Incident severity", all, x.label, x.count));
  i.status.forEach(x => add("Current incident status", all, x.label, x.count));
  add("Work order cohort", all, "Created", w.created);
  add("Work order cohort", all, "Currently pending", w.currentlyPending);
  add("Work order cohort", all, "Currently overdue", w.currentlyOverdue);
  add("Work order cohort", all, "Completed in interval", w.completedWithinWindow);
  add("Work order cohort", all, "Mean completion minutes within interval", w.averageCompletionMinutes, "min");
  w.status.forEach(x => add("Current work order status", all, x.label, x.count));
  add("Retrospective risk", all, "Assessed towers", r.risk.assessedTowers);
  add("Retrospective risk", all, "Unscored towers", r.risk.unscoredTowers);
  r.risk.levels.forEach(x => add("Retrospective risk level", all, x.label, x.count));
  r.risk.highestRisk.forEach(x => add("Latest selected observation (not forecast)", x.towerCode,
    x.riskLevel, x.riskScore, "index / 100", x.observedAtUtc, x.observedAtUtc));
  const csv = "\uFEFF" + rows.map(row => row.map(csvCell).join(",")).join("\r\n");
  const url = URL.createObjectURL(new Blob([csv], { type: "text/csv;charset=utf-8" }));
  const link = document.createElement("a");
  link.href = url;
  link.download = `telenexus-operations-${r.generatedAtUtc.slice(0, 10)}.csv`;
  document.body.appendChild(link);
  link.click();
  link.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}
