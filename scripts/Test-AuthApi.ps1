$ErrorActionPreference = "Stop"

$baseUrl = "http://127.0.0.1:5080"
$email = "admin@telenexus.example"
$script:passedTests = 0

$sessionA = $null
$sessionB = $null
$rotated = $null
$securePassword = $null

function Assert-Test {
    param(
        [bool]$Condition,
        [string]$Name
    )

    if (-not $Condition) {
        throw "FAIL: $Name"
    }

    $script:passedTests++

    Write-Host "PASS: $Name" -ForegroundColor Green
}

function Get-ApiStatus {
    param(
        [string]$Path,
        [string]$Method = "Get",
        [string]$AccessToken,
        [hashtable]$JsonBody
    )

    $parameters = @{
        Uri = "$baseUrl$Path"
        Method = $Method
        UseBasicParsing = $true
        ErrorAction = "Stop"
    }

    if ($AccessToken) {
        $parameters.Headers = @{
            Authorization = "Bearer $AccessToken"
        }
    }

    if ($null -ne $JsonBody) {
        $parameters.ContentType = "application/json"
        $parameters.Body = $JsonBody | ConvertTo-Json
    }

    try {
        $response = Invoke-WebRequest @parameters

        return [int]$response.StatusCode
    }
    catch {
        if ($null -eq $_.Exception.Response) {
            throw
        }

        return [int]$_.Exception.Response.StatusCode
    }
}

function New-Login {
    Invoke-RestMethod `
        -Uri "$baseUrl/api/auth/login" `
        -Method Post `
        -ContentType "application/json" `
        -Body $loginBody `
        -ErrorAction Stop
}

function Invoke-Refresh {
    param([string]$RefreshToken)

    Invoke-RestMethod `
        -Uri "$baseUrl/api/auth/refresh" `
        -Method Post `
        -ContentType "application/json" `
        -Body (@{
            refreshToken = $RefreshToken
        } | ConvertTo-Json) `
        -ErrorAction Stop
}

try {
    Write-Host ""
    Write-Host "===== TELENEXUS AUTH API TESTS =====" -ForegroundColor Cyan

    Assert-Test ((Get-ApiStatus -Path "/api/health") -eq 200) "Backend health"

    Assert-Test ((Get-ApiStatus -Path "/api/auth/me") -eq 401) "Anonymous profile request rejected"

    Assert-Test ((Get-ApiStatus -Path "/api/auth/logout" -Method Post) -eq 401) "Anonymous logout rejected"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/login" `
        -Method Post `
        -JsonBody @{
            email = $email
        }) -eq 400) "Missing password rejected"

    $unknownEmail = "test-$([Guid]::NewGuid().ToString('N'))@example.invalid"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/login" `
        -Method Post `
        -JsonBody @{
            email = $unknownEmail
            password = "InvalidTestCredential"
        }) -eq 401) "Unknown account rejected"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/refresh" `
        -Method Post `
        -JsonBody @{
            refreshToken = "invalid"
        }) -eq 400) "Malformed refresh token rejected"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/refresh" `
        -Method Post `
        -JsonBody @{
            refreshToken = ("0" * 64)
        }) -eq 401) "Unknown refresh token rejected"

    $securePassword = Read-Host "Enter administrator password" -AsSecureString

    $loginBody = @{
        email = $email
        password = [System.Net.NetworkCredential]::new("", $securePassword).Password
    } | ConvertTo-Json

    $sessionA = New-Login

    Assert-Test (
        -not [string]::IsNullOrEmpty($sessionA.accessToken) -and
        -not [string]::IsNullOrEmpty($sessionA.sessionId)
    ) "Login and session creation"

    Assert-Test (
        $sessionA.refreshToken -cmatch "^[A-F0-9]{64}$"
    ) "Refresh token format"

    Assert-Test (
        $sessionA.user.roles -contains "SystemAdministrator"
    ) "Administrator role verified"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/me" `
        -AccessToken $sessionA.accessToken) -eq 200) "Authenticated profile request"

    # Tamper with the JWT signature.
    $parts = $sessionA.accessToken.Split(".")

    $replacement = if ($parts[2][0] -eq "A") {
        "B"
    }
    else {
        "A"
    }

    $parts[2] = $replacement + $parts[2].Substring(1)

    $tamperedToken = $parts -join "."

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/me" `
        -AccessToken $tamperedToken) -eq 401) "Tampered JWT rejected"

    $sessionB = New-Login

    Assert-Test (
        $sessionA.sessionId -ne $sessionB.sessionId
    ) "Independent login sessions"

    $rotated = Invoke-Refresh $sessionA.refreshToken

    Assert-Test (
        $rotated.accessToken -ne $sessionA.accessToken
    ) "New access token issued"

    Assert-Test (
        $rotated.refreshToken -ne $sessionA.refreshToken
    ) "Refresh token rotation"

    Assert-Test (
        $rotated.sessionId -eq $sessionA.sessionId
    ) "Session ID preserved"

    $expiryDifference = [Math]::Abs(
        (
            [DateTimeOffset]$rotated.refreshTokenExpiresAtUtc -
            [DateTimeOffset]$sessionA.refreshTokenExpiresAtUtc
        ).TotalMilliseconds
    )

    Assert-Test (
        $expiryDifference -lt 1
    ) "Session expiry unchanged"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/me" `
        -AccessToken $rotated.accessToken) -eq 200) "Renewed access token works"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/refresh" `
        -Method Post `
        -JsonBody @{
            refreshToken = $sessionA.refreshToken
        }) -eq 401) "Refresh token replay rejected"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/me" `
        -AccessToken $sessionA.accessToken) -eq 401) "Replayed session old access token rejected"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/me" `
        -AccessToken $rotated.accessToken) -eq 401) "Replayed session new access token rejected"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/refresh" `
        -Method Post `
        -JsonBody @{
            refreshToken = $rotated.refreshToken
        }) -eq 401) "Replayed session refresh token rejected"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/me" `
        -AccessToken $sessionB.accessToken) -eq 200) "Other session remains active"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/logout" `
        -Method Post `
        -AccessToken $sessionB.accessToken) -eq 204) "Logout successful"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/me" `
        -AccessToken $sessionB.accessToken) -eq 401) "Logged-out JWT rejected"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/auth/refresh" `
        -Method Post `
        -JsonBody @{
            refreshToken = $sessionB.refreshToken
        }) -eq 401) "Logged-out refresh token rejected"

    Write-Host ""
    Write-Host "===== TEST SUMMARY =====" -ForegroundColor Cyan
    Write-Host "Passed: $script:passedTests" -ForegroundColor Green
    Write-Host "ALL AUTH API TESTS PASSED" -ForegroundColor Green
}
finally {
    # Best-effort cleanup of test sessions.
    foreach ($session in @($rotated, $sessionA, $sessionB)) {
        if ($null -ne $session -and $session.accessToken) {
            try {
                $null = Get-ApiStatus `
                    -Path "/api/auth/logout" `
                    -Method Post `
                    -AccessToken $session.accessToken
            }
            catch {
                # Do not hide the original test failure.
            }
        }
    }

    if ($null -ne $securePassword) {
        $securePassword.Dispose()
    }

    Remove-Variable `
        securePassword, loginBody, sessionA, sessionB, rotated, tamperedToken, parts, session `
        -ErrorAction SilentlyContinue
}