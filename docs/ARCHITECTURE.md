# Architecture and code walkthrough

## Design

TeleNexus is a modular monolith, not a collection of microservices. React
uses a REST API. The API is the composition root for dependency injection
and authentication/authorization. Application services orchestrate use
cases and algorithms. Repository contracts isolate SQL/EF persistence from
most application logic. The infrastructure layer implements contracts and
maps entities to PostgreSQL. Domain entities model business state. Identity
administration also uses ASP.NET Core Identity directly in Infrastructure.

```mermaid
flowchart LR
    Page["React pages / dialogs"] --> Session["In-memory session and API client"]
    Session --> Controller["API controllers / auth policies"]
    Controller --> Services["Application services and engines"]
    Worker["Scheduled generation"] --> Services
    Services --> Contracts["Repository interfaces"]
    Contracts --> Repository["EF Core implementations"]
    Repository --> PostgreSQL[("PostgreSQL")]
    Services --> Domain["Domain entities"]
```

The database is the source for inventory, recorded telemetry, incidents,
work orders, users and sessions. Simulation control state and model
evaluation snapshots are process-local. They are deliberately not
distributed across instances.

## File responsibilities

| Area | Main files / paths | Responsibility |
| --- | --- | --- |
| Startup | src/TeleNexus.Api/Program.cs | Service wiring, JWT and role policies, maintenance command dispatch and request pipeline |
| Release configuration | src/TeleNexus.Api/Deployment/DeploymentSecurity.cs | HTTPS gate, proxy trust, browser headers, HSTS and authentication-request throttling |
| Authentication | Auth/AuthService.cs, JwtTokenService.cs, JwtSettings.cs, RefreshTokenService.cs, SessionValidationService.cs (API) | Credential verification, signed JWT, rotation/replay checks and live DB-backed revocation/role validation |
| User administration | Controllers/UsersController.cs, Application/Users contracts, Infrastructure/Identity/UserDirectory.cs | Account lifecycle, administrator safeguards, password changes, role replacement, sessions and audits |
| Persistence | Infrastructure/Persistence/TeleNexusDbContext.cs and Migrations/ | Database relationships, indexes and revision history |
| Infrastructure inventory | CellTowersController.cs, Application/CellTowers/, Infrastructure/Repositories/ | Tower search, filtering, pagination and authorized writes |
| Monitoring | API/NetworkMonitoring/, Application/NetworkMonitoring/, Infrastructure/NetworkMonitoring/ | Bounded synthetic KPI generation, scheduled runs, health thresholds, topology and recorded history |
| Incidents & work orders | API/Controllers/IncidentsController.cs, WorkOrdersController.cs, Application/Incidents/, Infrastructure/Incidents/ | Severity evaluation, workflow rules, assignment, transitions, notes and status history |
| Explainable analysis | Application/Intelligence/NetworkIntelligenceEngine.cs, NetworkIntelligenceService.cs | Adverse KPI evidence, heuristic operational risk, median/MAD historical anomaly checks |
| Forecasting | Application/Forecasting/ForecastEngine.cs, ForecastScenario.cs, ForecastWorkspaceService.cs | Feature generation, time-separated training/holdout, regularized logistic regression, persistence comparison and cached results |
| Copilot | Application/Copilot/NetworkCopilotService.cs, API/Controllers/CopilotController.cs | Deterministic supported-question router; read-only answers with evidence |
| Reports | Application/Reporting/OperationsReportService.cs, Infrastructure/Reporting/ReportRepository.cs | Bounded date/region/source queries and aggregation; client CSV/print |
| Settings | SettingsController.cs, apps/web/src/settings/ | Current-session metadata; sanitized administration snapshot; per-account browser preferences |
| Frontend routes | apps/web/src/App.tsx | Route guard, role checks, lazy modules, loading and error recovery |
| Frontend layout | apps/web/src/components/layout/ | Sidebar, header, account menu, collapse and mobile behavior |
| Frontend data | apps/web/src/services/ and types/ | Typed API contracts and single-flight refresh-token rotation |
| Frontend pages | apps/web/src/pages/ and components/ | Dashboard, map, management forms, intelligence, reports and settings |
| Test infrastructure | tests/TeleNexus.Api.IntegrationTests/ | SQLite-isolated integration validation and production request pipeline tests |
| Deployment | Dockerfile, compose.yaml, .github/workflows/ci.yml | Combined web/API image, independent local PostgreSQL stack and CI checks |

Paths described by project shorthand are under src/TeleNexus.{Api,Application,Infrastructure}.

## Request path: authenticated tower list

1. React invokes authenticatedFetch with a same-origin API endpoint.
2. The in-memory session renews an expiring access token using a single shared
   refresh operation. The request is sent with an Authorization bearer header.
3. ASP.NET validates JWT signature, issuer, audience, algorithm and lifetime.
4. SessionValidationService verifies the non-revoked database session,
   active user and security-stamp match; current role membership is checked.
5. The tower-read policy controls the endpoint. CellTowerService applies
   validation and delegates the bounded query to the repository.
6. EF Core projects results; the controller returns a paginated JSON DTO.
7. React renders loading, result, empty or error state. A valid 403 is not
   treated as a missing page; backend checks remain the security boundary.

## Database groups

| Tables | Purpose |
| --- | --- |
| AspNetUsers / AspNetRoles / AspNetUserRoles and remaining Identity tables | Login identity and role membership |
| auth_sessions / refresh_tokens | Session ownership/expiry/revocation and hashed one-use refresh token history |
| cell_towers | Synthetic infrastructure inventory |
| network_nodes / network_links / tower_telemetry | Simulated topology and timestamped KPI observations |
| incidents / incident_status_history | Incident lifecycle and transitions |
| work_orders / work_order_status_history / work_order_notes | Maintenance workflow and audit trail |
| audit_log_entries | Administrative actions and simulation control audit events |
| __EFMigrationsHistory | Applied schema versions |

The historical business data and persisted sessions are not removed by
release engineering. The offline migration command applies pending migrations
only; it does not drop or recreate a database.

## Explainable AI and model evaluation

There are three distinct mechanisms:

1. **KPI simulation.** A deterministic seed and technology/state-aware ranges
   generate synthetic observations; these are not measurements of actual sites.
2. **Risk and anomaly scoring.** Configured incident thresholds drive a bounded
   heuristic risk index. A separate robust historical median/MAD detector flags
   departures from the earlier observations. Missing or stale samples are not
   fabricated as healthy data.
3. **Predictive model.** Eight-feature, L2-regularized logistic regression
   predicts the synthetic high/critical KPI target around 60 minutes later.
   Chronological holdout and purging reduce overlap between feature/label
   windows. Standardization is fitted on training only. Report accuracy,
   precision/recall, F1 and confusion matrix against current-state persistence;
   insufficient class diversity yields no evaluated model. Scores are not
   calibrated equipment-failure probabilities.

The Copilot is not an LLM or general agent. It routes supported read-only
questions to existing data and returns bounded evidence and suggestions.
This is intentionally deterministic and does not call paid AI APIs.
