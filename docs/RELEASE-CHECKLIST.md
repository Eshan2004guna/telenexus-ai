# v1.0.0 release verification

This is the intended release gate, not a claim that deployment has already
passed. The Phase 13 user-provided baseline was 49/49 integration tests and
a successful frontend build/lint. Phase 14 adds five integration tests.
Do not tag or publish a public deployment until the following checks are
actually run and reviewed.

## Automated checks

- [ ] Clean Release build of TeleNexus.slnx.
- [ ] All integration tests pass (expected 54, based on the 49-test baseline).
- [ ] Frontend ESLint and production build pass.
- [ ] Compare Vite's largest and initial JavaScript output to the Phase 13
      605.21 kB single bundle; validate actual split output, including CSS.
      Do not simply raise the chunk warning limit.
- [ ] Run the CI workflow: backend, frontend, disposable PostgreSQL container
      migration, seeded login, protected API, SPA deep link, unknown API and
      logout/revoked-token checks.
- [ ] Review dependency and image vulnerabilities, for example npm audit and
      dotnet list TeleNexus.slnx package --vulnerable --include-transitive.
      Investigate findings; avoid blind dependency upgrades.
- [ ] Review the staged patch and scan it for secrets and generated artifacts.

## Manual development smoke checks

- [ ] Administrator, Engineer and Viewer can sign in and see their own roles.
- [ ] Viewer can read Infrastructure but cannot create, edit or delete towers
      or open administrator settings; unauthorized writes return 403.
- [ ] Refresh rotation, replay protection, logout and invalid token paths
      work; run Test-AuthApi.ps1 and Test-RbacApi.ps1.
- [ ] Tower CRUD/search/pagination regression passes (Test-CellTowerApi.ps1
      creates and cleans its own temporary tower).
- [ ] Verify map tiles, topology, telemetry and background generation.
- [ ] Verify incident and work-order actions with separate synthetic records.
- [ ] AI risk analysis shows supporting evidence and stale-data handling.
- [ ] Isolated predictive benchmark completes and reports its holdout metrics;
      insufficient stored history is correctly marked Collecting.
- [ ] Copilot answers supported questions without mutating records.
- [ ] Reports export CSV and print correctly; excluded/missing samples remain explicit.
- [ ] Preferences persist per browser and account; direct route access and
      navigation work after lazy loading.
- [ ] Ensure pages work at desktop/mobile sizes and inspect the browser
      console and network tab for errors, including chunk-load failures.

## Deployment checks (only if publishing)

- [ ] Review credentials, runtime DB privileges and backup/restore procedure.
- [ ] Run explicit migrations with the API stopped; verify schema and readiness.
- [ ] HTTPS certificate is valid; HTTP requests are blocked or redirected at ingress.
- [ ] Trusted proxy settings accept only the intended peer; forged headers cannot
      turn an untrusted HTTP request into a secure one.
- [ ] Login is disabled by default and works only after controlled HTTPS opt-in;
      verify throttling, token invalidation, HSTS and CSP with real browser requests.
- [ ] Confirm no public Development endpoint, default password, secrets,
      sensitive logs, or publicly exposed DB port.
- [ ] Test the actual hosted environment rather than inferring readiness from
      SQLite or the local Docker demo. Address MFA/SSO and shared rate limiting
      before broad external use.

## Git release (after merge to main and successful checks)

```powershell
git switch main
git pull --ff-only origin main
git status
git log -1 --oneline
# Check whether this tag already exists locally or remotely.
git tag --list v1.0.0
git ls-remote --tags origin refs/tags/v1.0.0
# Only if main is clean, verified, and this tag is not in use:
git tag -a v1.0.0 -m "TeleNexus AI v1.0.0 - simulation and research prototype"
git push origin v1.0.0
```

Create release notes at https://github.com/Eshan2004guna/telenexus-ai/releases/new
using the existing tag. Clearly describe that the platform is a simulation
and research prototype, not a live network, not a production-certified NOC,
and not trained or validated on verified telecom equipment-failure data.
