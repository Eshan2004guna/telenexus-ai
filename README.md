# TeleNexus AI

**Intelligent telecom network operations — a full-stack simulation and research prototype.**

Release candidate for v1.0.0. The application manages synthetic network
infrastructure and observed simulated telemetry; it is not connected to a
telecommunications operator or authorized to make live network changes.

## Explore the application

| Workspace | What it demonstrates |
| --- | --- |
| Overview, Live Network Map | Inventory and recorded operational KPIs |
| Network Topology, Infrastructure | Simulated nodes/backhaul, telemetry and tower CRUD |
| Incidents, Work Orders | Severity classification, response lifecycle, maintenance and assignment |
| AI Intelligence | Explainable heuristic risk scoring and robust historical anomaly detection |
| Predictive Analytics | C# logistic regression, time-separated holdout evaluation and persistence baseline |
| AI Copilot | Read-only deterministic question router using recorded operational evidence |
| Reports & Analytics | Filtered KPI and workflow reports, CSV export and browser print/PDF |
| User Management, Settings | Identity, five RBAC roles, session controls, audit logs and workspace preferences |

## Architecture and stack

```mermaid
flowchart TD
    UI["React + TypeScript / Vite"] -->|"same-origin REST / JWT"| API["ASP.NET Core .NET 10 API"]
    API --> APP["Application: use cases, analysis and forecasting"]
    APP --> DOMAIN["Domain entities and rules"]
    API --> INF["Infrastructure: ASP.NET Identity / EF Core"]
    INF --> DOMAIN
    INF --> DB[("PostgreSQL")]
    SIM["Bounded background simulation and incident evaluation"] --> APP
    APP -->|"repository contracts"| INF
```

- React, TypeScript, Vite, Leaflet and Lucide icons.
- ASP.NET Core / C# with Domain, Application, Infrastructure and API projects.
- PostgreSQL, EF Core migrations, Identity, JWT and hashed rotating refresh tokens.
- C# KPI simulation, median/MAD anomaly analysis, heuristic risk indices and a deterministic logistic-regression experiment. No Python service, LLM, SignalR or external AI key is required.
- xUnit integration tests with SQLite isolation; PowerShell API regression scripts; Docker CI smoke checks use disposable PostgreSQL.
- UI loads heavy protected routes on demand; tokens remain in memory, browser preferences are account-scoped.

## Quick start

**Existing Windows development installation:** Keep your current user secrets,
database and local administrator. From the repository root in separate terminals:

```powershell
dotnet build
dotnet run --project src/TeleNexus.Api --no-build --no-launch-profile -- --urls http://127.0.0.1:5080 --environment Development
```

```powershell
npm ci --prefix apps/web
npm --prefix apps/web run dev
```

Open http://localhost:5173 and sign in. Do not reseed your existing database
just to run this release. No new EF migration is introduced in Phase 14.

**New installation:** See [Deployment guide](docs/DEPLOYMENT.md) for native
prerequisites, secret handling, database bootstrap and a separate local Docker
demo on port 8080. The Docker demo never maps the database to the host.

## Build and test

```powershell
dotnet build TeleNexus.slnx -c Release
dotnet test TeleNexus.slnx -c Release
npm --prefix apps/web run lint
npm --prefix apps/web run build
```

The Phase 13 baseline on the development machine passed 49 integration tests.
Phase 14 adds production transport, configuration and authentication tests.
Run the complete suite and the GitHub Actions workflow before creating v1.0.0.
The [release checklist](docs/RELEASE-CHECKLIST.md) describes required manual
checks and explicitly separates verified results from pending deployment work.

## Production safety boundary

Local password sign-in, refresh and logout are disabled by default outside
Development. A controlled HTTPS-only deployment can explicitly opt in; non-HTTPS
requests are rejected by the application. Do not expose the Development server
to the Internet. TLS, trusted proxy configuration, secrets, database backups,
operations monitoring and appropriate identity controls remain operator
responsibilities. The simulation and automatic incident generation remain
separately disabled by default outside Development.

The [deployment guide](docs/DEPLOYMENT.md) documents these controls and limitations,
including single-process state, absence of MFA/SSO, and per-instance rate limits.
This is a portfolio/research prototype, not a certified production NOC platform.

## Documentation

- [Architecture and code walkthrough](docs/ARCHITECTURE.md)
- [Local setup and deployment](docs/DEPLOYMENT.md)
- [Release and verification checklist](docs/RELEASE-CHECKLIST.md)

## Implementation roadmap

- [x] 01 Project foundation
- [x] 02 Database foundation
- [x] 03 Infrastructure API
- [x] 04 Frontend foundation
- [x] 05 Authentication and RBAC
- [x] 06 User management and audit
- [x] 07 Monitoring and telemetry
- [x] 08 Incidents and work orders
- [x] 09 Explainable network intelligence
- [x] 10 Predictive analytics
- [x] 11 Read-only Copilot
- [x] 12 Reports and analytics
- [x] 13 System settings
- [ ] 14 Release validation and deployment — implementation added; run release checks

## Data and project scope

All supplied infrastructure records and generated scenarios are synthetic.
TeleNexus AI is an independent university/portfolio engineering project, not
affiliated with a telecommunications company. Model outputs are decision-support
experiments, not validated equipment-failure probabilities.

## Phase 07 - Intelligent Network Monitoring & Telemetry

The network-monitoring module generates clearly labeled synthetic
telecommunications telemetry and simulated backhaul topology. It
does not represent a real telecom operator's network.

### Configurable simulation

The `NetworkMonitoring` configuration section controls:

- `Enabled`: initial simulator state.
- `AllowProductionControl`: permits production control endpoints.
- `IntervalSeconds`: background generation interval.
- `Seed`: deterministic synthetic-data seed.
- `MaxTowersPerRun`: maximum towers processed per run.
- `MaxTelemetryRowsPerRun`: maximum telemetry rows per run.
- `RetentionDays`: telemetry retention window.

Development enables the simulator by default. Production keeps the
simulator disabled unless `AllowProductionControl` is explicitly
enabled.

### Configurable health thresholds

The `NetworkMonitoring.HealthThresholds` section controls:

- `DegradedLatencyMs`: degraded latency threshold.
- `DegradedPacketLossPercent`: degraded packet-loss threshold.
- `DegradedNetworkUtilizationPercent`: degraded utilization threshold.
- `DegradedRsrpDbm`: degraded RSRP threshold.
- `DegradedAvailabilityPercent`: degraded availability threshold.
- `OfflinePacketLossPercent`: offline packet-loss threshold.
- `OfflineAvailabilityPercent`: offline availability threshold.
- `LinkDegradedUtilizationPercent`: degraded simulated-link threshold.
- `LinkOfflineUtilizationPercent`: offline simulated-link threshold.

### Network monitoring APIs

All read endpoints require an authenticated role accepted by the
existing tower-read policy. Simulation controls require
`SystemAdministrator`.

| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/api/network-monitoring/current` | Latest synthetic KPI for each tower |
| GET | `/api/network-monitoring/towers/{towerId}/history` | Bounded tower telemetry history |
| GET | `/api/network-monitoring/topology` | Simulated nodes and backhaul links |
| GET | `/api/network-monitoring/regions` | Regional KPI summaries |
| GET | `/api/network-monitoring/health` | Network health summary |
| GET | `/api/network-monitoring/simulation` | Simulation status |
| POST | `/api/network-monitoring/simulation/start` | Start simulation |
| POST | `/api/network-monitoring/simulation/stop` | Stop simulation |
| POST | `/api/network-monitoring/simulation/run` | Generate one bounded run |

History queries accept `page`, `pageSize`, `fromUtc`, and `toUtc`.
Telemetry is generated in UTC and retained according to
`RetentionDays`.

### Database migration

The `AddNetworkMonitoringFoundation` migration creates:

- `network_nodes`
- `network_links`
- `tower_telemetry`

It also adds tower/time indexes and foreign keys. Apply it only after
review and explicit database-migration approval.

## Phase 08 - Enterprise Incident and Work Order Management

The incident-management module uses existing cell towers and
telemetry to create clearly labeled simulated incident records.
Manual incident creation remains available to authorized operations
roles.

### Incident lifecycle

Incident status transitions are validated:

```text
Open -> Acknowledged -> Investigating -> Resolved -> Closed
```

Automatic incident generation uses configurable severity thresholds
and recovery hysteresis. Open incidents are de-duplicated per tower,
and alert cooldown prevents immediate duplicate generation after
resolution. Synthetic telemetry never resolves or changes manually
created incidents, and repeated or out-of-order samples are ignored.

### Work-order lifecycle

Work-order status transitions are validated:

```text
Open -> Assigned -> InProgress -> Completed -> Closed
```

Open, Assigned, and InProgress work orders may be Cancelled.
Network engineers may update only work orders assigned to them.
Administrators, NOC operators, and operations managers may manage
all work orders.

### Configurable incident thresholds

The `IncidentManagement` configuration section controls:

- `Enabled`: automatic generation state.
- `AllowProductionControl`: permits production control endpoints.
- `IntervalSeconds`: background generation interval.
- `RecoveryHysteresisMinutes`: recovery duration before resolution.
- `AlertCooldownMinutes`: duplicate-alert cooldown.
- Critical, High, and Medium latency, packet-loss, utilization,
  and availability thresholds.

Development enables automatic generation by default. Production
keeps it disabled unless explicitly configured.

### Incident and work-order APIs

Incident reads and work-order reads use the existing authenticated
role policy. Incident mutations require an operations role.
Work-order management requires administrator, NOC operator, or
operations-manager role. Work-order status updates also allow an
assigned network engineer.

| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/api/incidents` | Paginated incident directory |
| GET | `/api/incidents/{id}` | Incident details and status history |
| POST | `/api/incidents` | Create a manual incident |
| POST | `/api/incidents/{id}/acknowledge` | Acknowledge an incident |
| PUT | `/api/incidents/{id}/status` | Validate and change incident status |
| POST | `/api/incidents/generate` | Generate incidents from current telemetry |
| GET | `/api/incidents/dashboard` | Active incident and MTTR summary |
| GET | `/api/work-orders` | Paginated work-order directory |
| GET | `/api/work-orders/engineers` | Active engineer assignment options (work-order managers only) |
| GET | `/api/work-orders/{id}` | Work-order details, history and notes |
| POST | `/api/work-orders` | Create a work order |
| PUT | `/api/work-orders/{id}/assignment` | Assign a network engineer |
| PUT | `/api/work-orders/{id}/status` | Validate and change work-order status |
| POST | `/api/work-orders/{id}/notes` | Add an operational note |
| GET | `/api/work-orders/dashboard` | Work-order status summary |

Incident queries support `search`, `severity`, `status`, `towerId`,
`isSimulated`, `page`, and `pageSize`. Work-order queries support
`search`, `status`, `priority`, `incidentId`,
`assignedEngineerId`, `page`, and `pageSize`.

### Database migration

The `AddIncidentAndWorkOrderFoundation` migration creates:

- `incidents`
- `incident_status_history`
- `work_orders`
- `work_order_status_history`
- `work_order_notes`

It adds lifecycle, assignment, due-date, tower, incident and
timestamp indexes. It creates a partial unique PostgreSQL index that
allows only one open incident per tower. Apply it only after review
and explicit database-migration approval.

## Phase 09 — Explainable Network Intelligence

The `/intelligence` workspace reads persisted network telemetry through authenticated read-only APIs:

- `GET /api/network-intelligence/current` — latest telemetry for each reporting tower, operational risk and health indices, assessment timestamp, quality, and ranked evidence.
- `GET /api/network-intelligence/towers/{towerId}` — selected tower assessment and bounded historical anomaly analysis. Returns 404 when there is no telemetry for the tower.

All existing tower-read roles have access. The module does not create incidents, mutate network equipment, or call an external AI service. Existing simulation and incident workflows remain independent. No migration or new credentials are required.

### Method and limitations

- The risk index is a **heuristic**, not a calibrated probability of a future failure. It reuses the configured Phase 08 incident limits for adverse latency, packet loss, utilization and availability. Each breached KPI contributes 25, 50 or 75 points (medium, high or critical). The strongest signal dominates; other signals contribute one fifth of their points. The score is capped at 100, and the health index is 100 minus risk. Recorded Offline state adds critical evidence; otherwise unexplained Degraded state adds medium evidence.
- Prioritized possible causes and recommendations are hypotheses tied to the observed KPI; they are not verified root causes. A network engineer must review them before acting.
- Samples older than max(300 seconds, 3 × configured monitoring interval), invalid core KPIs, unknown state or timestamps more than one minute in the future receive no numeric score. Reporting totals include only towers that have telemetry; silent/unregistered sites are not included in the average.
- Historical anomaly analysis uses up to 60 distinct earlier samples from the same tower and simulation source in the preceding 24 hours; minimum 12 valid earlier samples. The current sample is excluded. Adverse deviations are scaled by max(1.4826 × median absolute deviation, metric-specific minimum scale) and flagged at 3.5 or above. Floors are 5 ms latency, 0.5 percentage points packet loss, 3 points utilization, and 0.5 points availability. History is bounded by the latest sample; a mixed-source window may yield fewer eligible observations.
- Historical flags are separate from the present-time risk index, avoiding a false claim that the index predicts failure. A validated predictive model and evaluation against real outcomes are future work. Simulated telemetry is labelled in the UI; it must not be treated as evidence of a real operational outage.

Open AI Intelligence in the navigation, refresh analysis, and select a site to inspect the evidence. If no telemetry is present, start or run the existing development simulator from Network Topology. The historical baseline collects gradually. Run `dotnet test TeleNexus.slnx` and the frontend build/lint before merging.

## Phase 10 — Predictive Analytics

The Predictive Analytics workspace trains an eight-feature, L2-regularized binary logistic regression model in C# (250 deterministic full-batch gradient steps). No external model or new credentials are needed.

- `GET /api/predictive-analytics`: read the last completed reports for stored simulation and isolated scenario data.
- `POST /api/predictive-analytics/train`: administrator trains/evaluates against persisted **simulated** tower history and generates a forecast snapshot.
- `POST /api/predictive-analytics/benchmark`: administrator runs a reproducible artificial 12-site congestion/recovery scenario; this does not read or write operational tower records.

Only existing authenticated tower-read roles can view the results. Only administrators can run models; concurrent jobs are rejected. Results are kept in memory until replaced or the API process restarts. This is a local single-instance research workflow, not a distributed job system or permanent model registry. No database migration. The existing incident and intelligent analysis modules remain separate; the model does not modify or dispatch work orders.

### Experimental protocol

- Target: high or critical KPI condition according to Phase 08 incident limits at the first recorded sample between +60 and +65 minutes. Not hardware failure, outage probability or proof of causality.
- Inputs: current latency, packet loss, utilization and availability deficit, and their changes relative to a sample 10–15 minutes earlier. Only earlier data are used for features. Read at most 500 recent samples per tower for up to 100 simulated sites in the previous 24 hours; require a valid current, past and target sample. Origins spaced by at least 5 minutes per site. Invalid, unknown-state and real-source samples are excluded.
- Split: by globally ordered distinct feature timestamps at approximately 70% of labelled origin times; retain training examples only if their **target** is strictly earlier than the split. Holdout examples must originate at or after the split. Remove the gap examples. Standardization means and scales learned from training only, with bounded standardized values. Fit against training only. The split is chronological, not a held-out-tower or independently reserved real-network test.
- Gate: at least 30 training and 10 holdout examples; training needs at least 5 positives and 5 negatives, holdout at least 3 of each. If not, report Collecting and do not invent predictions or metrics. Fresh predictions require a recent sample (within max(5 min, 3 × simulation interval)) and sufficient earlier history.
- Evaluate at fixed model score 0.5, reporting accuracy, precision (N/A when undefined), recall, F1 and confusion matrix versus a persistence baseline (current high-risk state). These are experimental estimates on the observed simulation patterns. Test metrics have not been used for threshold tuning; performance below persistence must be reported honestly.
- Latest forecast scores are uncalibrated 0–100 logistic outputs with signed top model log-odds contributions. Snapshot timestamps and dataset source are displayed; don't treat old forecasts as live. The artificial benchmark has no operational meaning and must never be presented as real-network validation or a model trained on the stored data.

From the Predictive Analytics navigation, choose Stored simulation and Train & forecast. Several hours of varied history may be required. Choose Scenario benchmark and Run benchmark to demonstrate the pipeline immediately without modifying the database. Re-run `dotnet test TeleNexus.slnx` and the frontend build/lint.

### Phase 11 — Read-only AI Copilot

The **AI Copilot** workspace at `/copilot` uses a deterministic, allowlisted
question router to summarize the application's recorded data. It requires
authentication and the existing tower, incident and work-order read policies.
It does not use an LLM, a paid API, external data transfer, arbitrary execution,
or a database migration. Conversation history is held in page memory only;
questions are independent and no chat history is persisted by this feature.

- `POST /api/copilot/ask` accepts `{"question":"How is the network?"}` (1–300 characters).
- Supported prompts: network health, highest-risk towers, active incidents,
  work orders, cached forecast status, isolated scenario benchmark, and
  `Explain tower <exact tower code>`.
- Evidence cards contain source, observation/evaluation time where available,
  and a link to the corresponding workspace. Stale or invalid data is not scored.
- Forecast summaries distinguish synthetic benchmarking from stored simulation;
  expired forecast targets are not presented as forward predictions.
- Suggested explanations require engineer verification. Unsupported requests
  return help; the assistant never changes accounts, towers, incidents,
  work orders, sessions, or simulation state, or triggers model training.

Run the integration suite, frontend TypeScript/Vite build and ESLint before
merging. No new dependencies or database changes are required.

### Phase 12 — Operations Reports & Analytics

Authenticated users with the existing tower, incident and work-order read
policies can open `/reports` and request `GET /api/reports/operations`.
Use ISO-8601 `fromUtc` and `toUtc` values (inclusive start, exclusive end,
at most seven days), optional `region` and `isSimulated=true|false`.
The dashboard uses Sri Lanka local time for date controls and report labels;
the API and CSV use UTC. An omitted range defaults to the previous hour.

- Network and regional reports show sample-weighted availability, latency,
  packet loss, utilization and download means. Invalid observations are excluded;
  no valid observations yields null rather than a manufactured zero.
- Trend intervals are anchored to the selected start: one hour for windows up
  to 24 hours, six hours otherwise. Missing intervals remain missing.
- Incidents are the cohort opened within the interval, work orders the cohort
  created within the interval; work orders inherit the linked incident's source.
  Status/overdue counts are current, not reconstructed historical status.
  Mean resolution and completion include only members finishing within the window.
- Retrospective risk uses each site's latest selected sample and the existing
  operational risk engine at the sample time, not a live status or a forecast.
- CSV exports the displayed report data (with spreadsheet formula escaping);
  Print / PDF uses the browser print dialog. These exports contain operational
  aggregates, not user credentials or personal account data.
- Queries are read-only and bounded to 100,000 telemetry rows and 10,000 rows
  for each workflow type. Exceeding a budget returns HTTP 422 and asks for a
  shorter range/region; it never silently truncates a report. Multiple reads
  are not an atomic historical audit snapshot. Simulated and non-simulated
  sources are not mixed. Current inventory reflects the present database.

No migration or additional package is required.

### Phase 13 — Settings and effective configuration

The `/settings` workspace provides per-account, per-browser preferences:
default landing page, initial report interval (1/6/24 hours), desktop sidebar
collapse and reduced motion. Changes apply immediately and are stored under
a versioned local-storage key with the authenticated user's opaque ID.
Only allowlisted preference values are stored; no tokens, passwords, emails
or authorization decisions are saved by this preference store. Corrupt
values revert to safe defaults and blocked storage falls back to tab memory.
Explicit requested routes continue to take precedence over the landing choice.

- `GET /api/settings/session` returns creation and expiry of the authenticated
  current session and maximum access-token lifetime. The validated subject
  and session claims determine the record; no client-supplied user/session ID
  can select another session. The account panel uses the authenticated profile.
- `GET /api/settings/system` requires the existing administrator-only
  NetworkMonitoring.Control policy. It returns a bounded, explicitly
  allowlisted snapshot of database connectivity, environment, simulator status,
  incident automation configuration and non-secret health/risk thresholds.
  No raw connection settings, signing keys, tokens or exceptions are included.
- Start/stop simulation reuses the existing authorized, audited control APIs.
  The runtime schedule is process-local and is reset by startup configuration.
  Stopping telemetry does not stop the separate incident generator.
- Intervals, retention, thresholds and deployment configuration remain read-only
  in the UI; configure them via appsettings/environment before server startup.
  This avoids partially updating singleton options while workers are active.
- Local password login, refresh and logout were Development-only in
  the existing authentication design. Phase 14 adds explicit HTTPS-only
  opt-in for a controlled deployment, not a production-certified identity system.

No new migration or dependency is required.


## Phase 14 — Release engineering

Protected pages are dynamically imported with an accessible loading state and
an error boundary. The combined container serves the built SPA and API from one
origin, with explicit 404 behavior for unknown API routes. API responses use
no-store; content-hashed assets can be cached.

Production configuration adds HTTPS gating, exact-IP trusted forwarded headers,
optional 30-day HSTS, a restrictive browser security policy, sanitized exception
handling and fixed-window login/refresh throttling (30 requests per minute per IP
per API process). The local development workflow remains available on loopback.
The Docker demo uses a separate persisted database and explicit migration and
identity commands. CI builds both application layers, runs integration tests and
smoke-tests the disposable PostgreSQL-backed image. Actual release validation
must be completed on the target machine/CI; the image is not automatically
published or publicly deployed.
