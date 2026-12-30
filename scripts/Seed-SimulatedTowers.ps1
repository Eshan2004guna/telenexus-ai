param(
    [string]$ApiUrl = "http://127.0.0.1:5080",
    [string]$Email = "admin@telenexus.example"
)

$ErrorActionPreference = "Stop"
$endpoint = [Uri]$ApiUrl
if (!$endpoint.IsAbsoluteUri -or $endpoint.AbsolutePath -ne "/" -or
    $endpoint.Query -or $endpoint.Fragment -or $endpoint.UserInfo -or
    ($endpoint.Scheme -ne "https" -and ($endpoint.Scheme -ne "http" -or !$endpoint.IsLoopback))) {
    throw "Use an HTTPS API origin or an HTTP loopback development origin."
}
$ApiUrl = $ApiUrl.TrimEnd("/")
$baseUrl = "$ApiUrl/api/towers"

$csv = @'
Code,Name,Region,Latitude,Longitude,Technology,Status
TWR-SIM-CMB-001,Colombo Central,Western,6.9271,79.8612,4G/5G,Operational
TWR-SIM-GMP-001,Gampaha Central,Western,7.0873,80.0144,4G,Degraded
TWR-SIM-KLT-001,Kalutara Central,Western,6.5854,79.9607,4G,Operational
TWR-SIM-KDY-001,Kandy Central,Central,7.2906,80.6337,4G/5G,Operational
TWR-SIM-MTL-001,Matale Central,Central,7.4675,80.6234,4G,Operational
TWR-SIM-NEL-001,Nuwara Eliya Central,Central,6.9497,80.7891,4G,Degraded
TWR-SIM-GAL-001,Galle Coast,Southern,6.0535,80.2210,4G/5G,Operational
TWR-SIM-MTR-001,Matara Central,Southern,5.9497,80.5469,4G,Offline
TWR-SIM-HBT-001,Hambantota Central,Southern,6.1241,81.1185,4G,Operational
TWR-SIM-JFN-001,Jaffna Central,Northern,9.6615,80.0255,4G/5G,Operational
TWR-SIM-KLN-001,Kilinochchi Central,Northern,9.3803,80.3770,4G,Operational
TWR-SIM-VAV-001,Vavuniya Central,Northern,8.7514,80.4971,4G,Operational
TWR-SIM-TRI-001,Trincomalee Central,Eastern,8.5874,81.2152,4G/5G,Operational
TWR-SIM-BAT-001,Batticaloa Central,Eastern,7.7102,81.6924,4G,Degraded
TWR-SIM-AMP-001,Ampara Central,Eastern,7.2912,81.6724,4G,Operational
TWR-SIM-KUR-001,Kurunegala Central,North Western,7.4863,80.3623,4G/5G,Operational
TWR-SIM-PTL-001,Puttalam Central,North Western,8.0362,79.8283,4G,Operational
TWR-SIM-CHL-001,Chilaw Central,North Western,7.5758,79.7953,4G,Operational
TWR-SIM-ANU-001,Anuradhapura Central,North Central,8.3114,80.4037,4G/5G,Operational
TWR-SIM-POL-001,Polonnaruwa Central,North Central,7.9403,81.0188,4G,Operational
TWR-SIM-MED-001,Medawachchiya Central,North Central,8.5400,80.4900,4G,Degraded
TWR-SIM-BAD-001,Badulla Central,Uva,6.9934,81.0550,4G,Operational
TWR-SIM-MON-001,Monaragala Central,Uva,6.8728,81.3507,4G,Offline
TWR-SIM-ELLA-001,Ella Central,Uva,6.8667,81.0466,4G,Operational
TWR-SIM-RAT-001,Ratnapura Central,Sabaragamuwa,6.7056,80.3847,4G/5G,Operational
TWR-SIM-KEG-001,Kegalle Central,Sabaragamuwa,7.2513,80.3464,4G,Degraded
TWR-SIM-BAL-001,Balangoda Central,Sabaragamuwa,6.6498,80.6937,4G,Operational
'@

$securePassword = Read-Host "Enter administrator password" -AsSecureString
$login = $null
$headers = $null
try {
    $loginBody = @{
        email = $Email
        password = [System.Net.NetworkCredential]::new("", $securePassword).Password
    } | ConvertTo-Json
    $login = Invoke-RestMethod -Uri "$ApiUrl/api/auth/login" -Method Post `
        -ContentType "application/json" -Body $loginBody -MaximumRedirection 0 -TimeoutSec 30
    Remove-Variable loginBody -ErrorAction SilentlyContinue
    $headers = @{ Authorization = "Bearer $($login.accessToken)" }
    if ($login.user.roles -notcontains "SystemAdministrator") {
        throw "Use a system administrator account."
    }

    $rows = $csv | ConvertFrom-Csv

    $created = 0
    $skipped = 0

    Write-Host "Checking TeleNexus API..." -ForegroundColor Cyan

    Invoke-RestMethod `
        -Uri "${baseUrl}?page=1&pageSize=1" `
        -Method Get -Headers $headers -MaximumRedirection 0 -TimeoutSec 30 | Out-Null

    Write-Host "Seeding simulated towers..." -ForegroundColor Cyan

    foreach ($row in $rows) {

        $body = @{
            towerCode = $row.Code
            name = "Simulated $($row.Name) Tower"
            region = $row.Region

            latitude = [decimal]::Parse(
                $row.Latitude,
                [System.Globalization.CultureInfo]::InvariantCulture
            )

            longitude = [decimal]::Parse(
                $row.Longitude,
                [System.Globalization.CultureInfo]::InvariantCulture
            )

            technology = $row.Technology
            status = $row.Status

        } | ConvertTo-Json -Compress

        try {
            Invoke-RestMethod `
                -Uri $baseUrl `
                -Method Post `
                -Headers $headers `
                -MaximumRedirection 0 `
                -ContentType "application/json" `
                -Body $body `
                -TimeoutSec 30 | Out-Null

            $created++

            Write-Host "CREATED: $($row.Code)" `
                -ForegroundColor Green
        }
        catch {
            $response = $_.Exception.Response

            if ($null -ne $response -and
                [int]$response.StatusCode -eq 409) {

                $skipped++

                Write-Host "SKIPPED: $($row.Code) already exists" `
                    -ForegroundColor Yellow
            }
            else {
                throw
            }
        }
    }

    $result = Invoke-RestMethod `
        -Uri "${baseUrl}?page=1&pageSize=1" `
        -Method Get -Headers $headers -MaximumRedirection 0 -TimeoutSec 30

    Write-Host ""
    Write-Host "===== SEEDING SUMMARY =====" -ForegroundColor Cyan
    Write-Host "Created: $created"
    Write-Host "Skipped: $skipped"
    Write-Host "Total database towers: $($result.totalCount)"
    Write-Host "Seeding completed." -ForegroundColor Green
}
finally {
    if ($headers) {
        try {
            $null = Invoke-RestMethod -Uri "$ApiUrl/api/auth/logout" -Method Post `
                -Headers $headers -MaximumRedirection 0 -TimeoutSec 15
        }
        catch { Write-Warning "Logout failed; revoke the seed session from User Management." }
    }
    $securePassword.Dispose()
    Remove-Variable securePassword, loginBody, login, headers -ErrorAction SilentlyContinue
}
