$ErrorActionPreference = "Stop"

$apiUrl = "http://127.0.0.1:5080"
$baseUrl = "$apiUrl/api/towers"

$testId = $null
$securePassword = $null
$login = $null
$loginBody = $null
$headers = $null
$script:passed = 0

function Assert-Test {
    param(
        [bool]$Condition,
        [string]$Name
    )

    if (-not $Condition) {
        throw "FAIL: $Name"
    }

    $script:passed++

    Write-Host "PASS: $Name" -ForegroundColor Green
}

function Expect-Status {
    param(
        [scriptblock]$Request,
        [int]$Expected,
        [string]$Name
    )

    try {
        $response = & $Request

        $actual = [int]$response.StatusCode
    }
    catch {
        if ($null -eq $_.Exception.Response) {
            throw
        }

        $actual = [int]$_.Exception.Response.StatusCode
    }

    Assert-Test ($actual -eq $Expected) $Name
}

Write-Host "`n===== TELENEXUS API TESTS =====" `
    -ForegroundColor Cyan

$code = "TWR-TEST-" + `
    [Guid]::NewGuid().ToString("N").Substring(0, 12)

try {
    # Backend health

    $health = Invoke-RestMethod `
        -Uri "$apiUrl/api/health"

    Assert-Test ($health.status -eq "healthy") `
        "Backend health"

    # Database health

    $dbHealth = Invoke-RestMethod `
        -Uri "$apiUrl/api/health/database"

    Assert-Test ($dbHealth.database -eq "connected") `
        "Database connection"

    # Administrator authentication

    $securePassword = Read-Host `
        "Enter administrator password" `
        -AsSecureString

    $loginBody = @{
        email = "admin@telenexus.example"
        password = [System.Net.NetworkCredential]::new(
            "",
            $securePassword
        ).Password
    } | ConvertTo-Json

    $login = Invoke-RestMethod `
        -Uri "$apiUrl/api/auth/login" `
        -Method Post `
        -ContentType "application/json" `
        -Body $loginBody

    $loginBody = $null

    $securePassword.Dispose()
    $securePassword = $null

    if (
        [string]::IsNullOrWhiteSpace($login.accessToken) -or
        $login.user.roles -notcontains "SystemAdministrator"
    ) {
        throw "Administrator authentication failed."
    }

    $headers = @{
        Authorization = "Bearer $($login.accessToken)"
    }

    Write-Host "Administrator authenticated." `
        -ForegroundColor Cyan

    # Pagination

    $page1 = Invoke-RestMethod `
        -Uri "${baseUrl}?page=1&pageSize=5" `
        -Headers $headers

    $page2 = Invoke-RestMethod `
        -Uri "${baseUrl}?page=2&pageSize=5" `
        -Headers $headers

    Assert-Test ($page1.items.Count -eq 5) `
        "Pagination page 1"

    Assert-Test ($page2.items.Count -eq 5) `
        "Pagination page 2"

    Assert-Test ($page2.page -eq 2) `
        "Page number"

    $firstIds = @(
        $page1.items | ForEach-Object { $_.id }
    )

    $overlap = @(
        $page2.items | Where-Object {
            $firstIds -contains $_.id
        }
    )

    Assert-Test ($overlap.Count -eq 0) `
        "Pagination without overlapping records"

    # Search

    $search = Invoke-RestMethod `
        -Uri "${baseUrl}?search=Colombo" `
        -Headers $headers

    $wrongSearch = @(
        $search.items | Where-Object {
            $_.name -notlike "*Colombo*" -and
            $_.towerCode -notlike "*Colombo*"
        }
    )

    Assert-Test (
        $search.totalCount -gt 0 -and
        $wrongSearch.Count -eq 0
    ) "Search by name or code"

    # Region filtering

    $western = Invoke-RestMethod `
        -Uri "${baseUrl}?region=Western" `
        -Headers $headers

    $wrongRegion = @(
        $western.items | Where-Object {
            $_.region -ne "Western"
        }
    )

    Assert-Test (
        $western.totalCount -gt 0 -and
        $wrongRegion.Count -eq 0
    ) "Region filtering"

    # Status filtering

    $offline = Invoke-RestMethod `
        -Uri "${baseUrl}?status=Offline" `
        -Headers $headers

    $wrongStatus = @(
        $offline.items | Where-Object {
            $_.status -ne "Offline"
        }
    )

    Assert-Test (
        $offline.totalCount -gt 0 -and
        $wrongStatus.Count -eq 0
    ) "Status filtering"

    # Invalid pagination

    Expect-Status {
        Invoke-WebRequest `
            -Uri "${baseUrl}?pageSize=101" `
            -Headers $headers `
            -UseBasicParsing
    } 400 "Invalid page size rejected"

    # Temporary test tower

    $body = @{
        towerCode = $code
        name = "Automated API Test Tower"
        region = "Western"
        latitude = 6.9
        longitude = 79.8
        technology = "4G"
        status = "Operational"
    }

    Write-Host "Temporary test tower: $code"

    # Create tower

    $created = Invoke-WebRequest `
        -Uri $baseUrl `
        -Method Post `
        -Headers $headers `
        -ContentType "application/json" `
        -Body ($body | ConvertTo-Json) `
        -UseBasicParsing

    $tower = $created.Content | ConvertFrom-Json

    $testId = $tower.id

    Assert-Test ($created.StatusCode -eq 201) `
        "POST tower"

    # Read tower by ID

    $single = Invoke-RestMethod `
        -Uri "$baseUrl/$testId" `
        -Headers $headers

    Assert-Test ($single.towerCode -eq $code) `
        "GET tower by ID"

    # Duplicate validation

    Expect-Status {
        Invoke-WebRequest `
            -Uri $baseUrl `
            -Method Post `
            -Headers $headers `
            -ContentType "application/json" `
            -Body ($body | ConvertTo-Json) `
            -UseBasicParsing
    } 409 "Duplicate tower rejected"

    # Update tower

    $body.status = "Degraded"

    $updated = Invoke-RestMethod `
        -Uri "$baseUrl/$testId" `
        -Method Put `
        -Headers $headers `
        -ContentType "application/json" `
        -Body ($body | ConvertTo-Json)

    Assert-Test ($updated.status -eq "Degraded") `
        "PUT tower"

    # Invalid latitude

    $body.latitude = 200

    Expect-Status {
        Invoke-WebRequest `
            -Uri "$baseUrl/$testId" `
            -Method Put `
            -Headers $headers `
            -ContentType "application/json" `
            -Body ($body | ConvertTo-Json) `
            -UseBasicParsing
    } 400 "Invalid latitude rejected"

    # Delete tower

    Expect-Status {
        Invoke-WebRequest `
            -Uri "$baseUrl/$testId" `
            -Method Delete `
            -Headers $headers `
            -UseBasicParsing
    } 204 "DELETE tower"

    # Verify deletion

    Expect-Status {
        Invoke-WebRequest `
            -Uri "$baseUrl/$testId" `
            -Headers $headers `
            -UseBasicParsing
    } 404 "Deleted tower not found"

    $testId = $null
}
finally {
    # Clean up temporary tower if a test fails

    if ($testId -and $headers) {
        try {
            Invoke-WebRequest `
                -Uri "$baseUrl/$testId" `
                -Method Delete `
                -Headers $headers `
                -UseBasicParsing | Out-Null
        }
        catch {
            if (
                $null -eq $_.Exception.Response -or
                [int]$_.Exception.Response.StatusCode -ne 404
            ) {
                Write-Warning "Cleanup failed for $code"
            }
        }
    }

    # Revoke authentication session

    if ($headers) {
        try {
            Invoke-RestMethod `
                -Uri "$apiUrl/api/auth/logout" `
                -Method Post `
                -Headers $headers | Out-Null

            Write-Host "Administrator session closed." `
                -ForegroundColor Cyan
        }
        catch {
            Write-Warning "Session logout failed."
        }
    }

    # Clear sensitive variables

    if ($securePassword) {
        $securePassword.Dispose()
    }

    Remove-Variable `
        securePassword, loginBody, login, headers `
        -ErrorAction SilentlyContinue
}

Write-Host "`n===== TEST SUMMARY =====" `
    -ForegroundColor Cyan

Write-Host "Passed: $script:passed"

Write-Host "ALL API TESTS PASSED" `
    -ForegroundColor Green