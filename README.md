# TeleNexus AI

**AI-Powered Telecom Network Operations & Intelligence Platform**

> Status: Under Development

## Overview

TeleNexus AI is an intelligent telecommunications network management platform designed to monitor network infrastructure, detect anomalies, forecast network traffic, and support incident management using artificial intelligence.

The project uses simulated telecommunications infrastructure and synthetic network data.

## Key Features

- Real-time Network Monitoring
- Cell Tower Management
- Network Topology Visualization
- Virtual Network Simulator
- Network Incident Management
- AI-Powered Anomaly Detection
- Network Traffic Forecasting
- Intelligent Fault Classification
- AI Network Engineer Assistant
- Role-Based Access Control
- Performance Analytics and Reporting

## System Architecture

```mermaid
flowchart TD
    A[React Frontend] --> B[ASP.NET Core API]
    B --> C[(PostgreSQL)]
    B --> D[Python AI Service]
    E[Network Simulator] --> B
    D --> B
    B --> F[Incident Management]
```

## Technology Stack

| Layer | Technology |
|---|---|
| Frontend | React, TypeScript, Vite |
| Backend | C#, ASP.NET Core Web API |
| Database | PostgreSQL |
| ORM | Entity Framework Core |
| AI Service | Python, FastAPI |
| Machine Learning | Scikit-learn, Pandas, NumPy |
| Real-Time Communication | SignalR |
| Testing | xUnit, pytest, Playwright |
| Version Control | Git, GitHub |
| DevOps | Docker, GitHub Actions |

## Artificial Intelligence Capabilities

- Network anomaly detection using machine learning
- Network traffic and congestion forecasting
- Intelligent network fault classification
- Predictive maintenance research
- Evidence-based incident recommendations
- Technical document retrieval and AI assistance

## Development Roadmap

- [ ] Phase 01 - Project Foundation
- [ ] Phase 02 - Database and Authentication
- [ ] Phase 03 - Network Infrastructure Management
- [ ] Phase 04 - Virtual Network Simulator
- [ ] Phase 05 - Real-Time Network Monitoring
- [ ] Phase 06 - Incident Management
- [ ] Phase 07 - Machine Learning Fundamentals
- [ ] Phase 08 - AI Anomaly Detection
- [ ] Phase 09 - Network Traffic Forecasting
- [ ] Phase 10 - AI Fault Classification
- [ ] Phase 11 - AI Engineer Assistant
- [ ] Phase 12 - Testing and Security
- [ ] Phase 13 - Deployment and Documentation

## Project Objectives

- Develop an industry-oriented telecommunications software prototype.
- Implement modern full-stack application architecture.
- Process and visualize real-time network telemetry.
- Train, evaluate, and integrate machine learning models.
- Apply software engineering best practices.

## Data and Project Scope

This project uses synthetic network data and virtual telecommunications infrastructure for development, testing, and educational purposes.

TeleNexus AI is an independent engineering project and is not affiliated with any telecommunications company.

## Getting Started

Installation and configuration instructions will be added after the initial working version is completed.

## Production HTTPS/TLS and HSTS Requirements

The production deployment must terminate TLS before requests reach
the ASP.NET Core API:

- Serve the API only through HTTPS with a valid, automatically
  renewed certificate.
- Redirect all HTTP requests to HTTPS at the load balancer,
  ingress controller, reverse proxy, or equivalent edge.
- Configure trusted proxy forwarded headers so the application
  receives the original scheme and host.
- Enable HSTS for HTTPS responses using a deployment-specific
  `max-age`, include-subdomains policy where appropriate, and
  preload only after confirming every subdomain supports HTTPS.
- Never expose authentication, refresh-token, password-reset,
  user-management, or bearer-token endpoints over plaintext HTTP.
- Keep development-only authentication endpoints disabled outside
  Development, as enforced by the API.

The application does not replace edge TLS enforcement. In a
production environment, configure the platform ingress or reverse
proxy to redirect HTTP to HTTPS and emit the
`Strict-Transport-Security` header. HSTS should not be enabled on
localhost or on an environment that still serves HTTP.

## Project Status

Currently in the initial development phase.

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
