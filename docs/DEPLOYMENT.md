# Installation and deployment

## 1. Requirements

- .NET 10 SDK, Node.js 24 (LTS line), npm, Git.
- PostgreSQL 18 or the supported PostgreSQL configuration for the project.
- Optional Docker Desktop with Compose v2, running Linux containers.
- Use an isolated development database; do not run test or bootstrap commands on a
  customer or shared production database.

## 2. Native Windows setup (fresh development install only)

Create an empty database and an application role with access to its schema
using your PostgreSQL administrator tooling. Keep real passwords out of
source control. The local development connection string and JWT settings may
be supplied by ASP.NET Core user secrets, or by environment variables in the
same PowerShell process. For example, from the repository root:

```powershell
$pgPassword = Read-Host "Database application password" -AsSecureString
$pgPlain = [System.Net.NetworkCredential]::new("", $pgPassword).Password
# Use a random hexadecimal database password for this example (no delimiters).
$env:ConnectionStrings__TeleNexus = "Host=localhost;Port=5432;Database=telenexus_ai;Username=telenexus_app;Password=$pgPlain"
$env:Jwt__Issuer = "TeleNexus.Local"
$env:Jwt__Audience = "TeleNexus.Local.Web"
$env:Jwt__SigningKey = [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$pgPassword.Dispose()
Remove-Variable pgPlain, pgPassword
dotnet run --project src/TeleNexus.Api --no-launch-profile -- --environment Development --migrate-database
```

Use PowerShell 7 for the static `RandomNumberGenerator.GetBytes(int)` method.
Use the same signing key between restarts if existing sessions must remain valid.
Do not regenerate a configured application's signing key for an ordinary update.
A single administrator bootstrap (only on a fresh database) uses a separate
command, with a securely prompted password:

```powershell
$adminPassword = Read-Host "Initial administrator password (15+ characters, mixed case, digit, symbol)" -AsSecureString
try {
    $env:IdentityBootstrap__Email = "admin@telenexus.example"
    $env:IdentityBootstrap__Password = [System.Net.NetworkCredential]::new("", $adminPassword).Password
    dotnet run --project src/TeleNexus.Api --no-launch-profile -- --environment Development --seed-identity
    if ($LASTEXITCODE -ne 0) { throw "Identity initialization failed." }
}
finally {
    Remove-Item Env:IdentityBootstrap__Password, Env:IdentityBootstrap__Email -ErrorAction SilentlyContinue
    $adminPassword.Dispose()
}
```

Run API and Vite in two terminals as shown in the README. The API needs the
same configured database and JWT variables (or user secrets). For native
development only, once the API is running, the authenticated seed script
creates up to 28 synthetic sites and skips duplicate tower codes:

```powershell
.\scripts\Seed-SimulatedTowers.ps1
```

## 3. Local all-in-one Docker demo (optional)

This is a new independent database in a Docker named volume; it does not use
or reset your Windows PostgreSQL database. It binds HTTP only to IPv4 loopback
at port 8080 and deliberately enables Development authentication and simulation.
Never publish it through public ingress. Create a fresh ignored .env file
from .env.example; do not overwrite an existing .env or change a database
volume's password casually. Example in PowerShell 7:

```powershell
if (Test-Path .env) { throw ".env already exists; review it instead of overwriting." }
$dbSecret = [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$jwtSecret = [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
@("POSTGRES_PASSWORD=$dbSecret", "TELENEXUS_JWT_KEY=$jwtSecret") | Set-Content -Encoding ascii .env
Remove-Variable dbSecret, jwtSecret
docker compose build api
docker compose up -d --wait db
docker compose run --rm api --migrate-database
```

Stop if any command fails. Seed once (the runtime container does not receive
the bootstrap password):

```powershell
$adminPassword = Read-Host "Initial administrator password" -AsSecureString
try {
    $env:IdentityBootstrap__Email = "admin@telenexus.example"
    $env:IdentityBootstrap__Password = [System.Net.NetworkCredential]::new("", $adminPassword).Password
    docker compose run --rm -e IdentityBootstrap__Email -e IdentityBootstrap__Password api --seed-identity
    if ($LASTEXITCODE -ne 0) { throw "Identity initialization failed." }
}
finally {
    Remove-Item Env:IdentityBootstrap__Email, Env:IdentityBootstrap__Password -ErrorAction SilentlyContinue
    $adminPassword.Dispose()
}
docker compose up -d api
Invoke-RestMethod http://localhost:8080/api/health/database
.\scripts\Seed-SimulatedTowers.ps1 -ApiUrl "http://localhost:8080"
```

Open http://localhost:8080. API and SPA share the same origin. The compiled web
assets reside in the runtime image's wwwroot. The container uses the base
image's non-root application UID. Docker Desktop or the Docker daemon controls
access to container environment variables; this local demo does not provide a
production-grade secret vault. `docker compose down` stops the stack and retains
data; **do not use -v** unless you deliberately intend to erase the disposable
demo database. Update by rebuilding, backing up the database and applying
reviewed migrations while the API is stopped.

## 4. Controlled HTTPS-only deployment

The image is a deployable single-instance release artifact, not an automatic
cloud deployment. Set ASPNETCORE_ENVIRONMENT=Production (not Development).
Inject database credentials and JWT issuer, audience and Base64 key through
the platform's protected secret mechanism. Configure a unique deployment host
in AllowedHosts (semicolon-separated hostnames). Direct Kestrel HTTPS requires
a valid certificate, its protected mount, and an HTTPS endpoint; for example
configure ASPNETCORE_URLS=https://+:8443 and
ASPNETCORE_Kestrel__Certificates__Default__Path / __Password via secrets and
mount permissions. Do not use a development certificate for public traffic.

Alternatively terminate TLS at an ingress with a valid certificate and
renewal. Redirect HTTP to HTTPS at the edge before users submit credentials.
Keep the API listener private, configure Deployment__TrustedProxy to the
**exact peer IP address** of the single trusted proxy, and require it to
replace untrusted X-Forwarded-For and X-Forwarded-Proto headers. Do not enable
ASPNETCORE_FORWARDEDHEADERS_ENABLED, clear trust lists to trust all, or expose
the upstream HTTP port publicly. The application accepts at most one forwarded
hop. If the proxy cannot be identified reliably, use direct TLS or adapt and
review the network architecture before deployment.

| Configuration key (environment form) | Safe default / intent |
| --- | --- |
| ConnectionStrings__TeleNexus | Required, no embedded credentials |
| Jwt__Issuer, Jwt__Audience, Jwt__SigningKey | Required; key is Base64, at least 32 random bytes |
| AllowedHosts | Localhost/loopback only; set the actual ingress host |
| Authentication__AllowLocalPasswordLogin | false outside Development; opt in only for a controlled HTTPS demo |
| Deployment__TrustedProxy | Empty; exact approved proxy IP if TLS terminates there |
| Deployment__EnableHsts | false; set true after validating HTTPS for the real domain (30 days, no preload/subdomains) |
| NetworkMonitoring__Enabled / __AllowProductionControl | false / false; only enable for a clearly identified simulation demo |
| IncidentManagement__Enabled / __AllowProductionControl | false / false; independent of telemetry generation |

All non-Development requests require HTTPS, including health probes; use
HTTPS or a properly trusted ingress health route. API responses are no-store.
Login and refresh share an IP limiter (30 requests/minute per process);
account lockout remains in place. The browser CSP permits same-origin
scripts and connections, inline styles used by charts/maps, and images from
the default OpenStreetMap tile host. Custom tile origins require a reviewed
policy adjustment. Do not loosen script policy unnecessarily. OpenAPI and RBAC
test-account seeding stay Development-only.

Run `dotnet TeleNexus.Api.dll --migrate-database` using a temporary privileged
migration identity in an approved offline maintenance job, before starting the
API with its narrower runtime database role. Review generated migration SQL,
have a tested backup/restore plan, and never auto-migrate multiple replicas.
For a first controlled deployment only, opt in to local password login and
invoke `--seed-identity` with IdentityBootstrap__Action=seed-admin plus
protected initial email/password secret values. Remove bootstrap credentials
afterwards. The existing seeder refuses to elevate a pre-existing non-admin or
create an additional initial administrator; do not bootstrap concurrently.

### Operational limits

Before any Internet-exposed release, review MFA/SSO, abuse controls at ingress,
password recovery policy, TLS renewal, persistent protected data-protection
keys, audit/telemetry retention, backup/restore, dependency scanning, incident
response and monitoring. This application does not implement MFA/SSO, a
distributed rate limiter, or a clustered simulator/model cache. Run a single
replica until those stateful workloads have a coordinated design. Session
tokens are memory-only in the browser, so a full refresh requires sign-in.
JWTs remain valid until expiry/revocation; rotate signing keys deliberately
and plan session invalidation. Model benchmark results are process-local.
No real telecom network is connected.

### Official framework references

- [ASP.NET Core trusted proxy configuration](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0)
- [Rate limiting middleware](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0)
- [API exception responses](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling-api?view=aspnetcore-10.0)
