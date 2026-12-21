$ErrorActionPreference = "Stop"

$baseUrl = "http://localhost:5080/api/towers"
$testId = $null

function Assert-Test {
    param(
        [bool]$Condition,
        [string]$Name
    )

    if (-not $Condition) {
        throw "FAIL: $Name"
    }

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

Write-Host "===== TELENEXUS API TESTS =====" `
    -ForegroundColor Cyan

$health = Invoke-RestMethod `
    -Uri "http://localhost:5080/api/health"

Assert-Test ($health.status -eq "healthy") `
    "Backend health"

$dbHealth = Invoke-RestMethod `
    -Uri "http://localhost:5080/api/health/database"

Assert-Test ($dbHealth.database -eq "connected") `
    "Database connection"

$page1 = Invoke-RestMethod `
    -Uri "${baseUrl}?page=1&pageSize=5"

$page2 = Invoke-RestMethod `
    -Uri "${baseUrl}?page=2&pageSize=5"

Assert-Test ($page1.items.Count -eq 5) `
    "Pagination page 1"

Assert-Test ($page2.items.Count -eq 5) `
    "Pagination page 2"

Assert-Test ($page2.page -eq 2) `
    "Page number"

$firstIds = @($page1.items | ForEach-Object { $_.id })

$overlap = @(
    $page2.items | Where-Object {
        $firstIds -contains $_.id
    }
)

Assert-Test ($overlap.Count -eq 0) `
    "Pagination without overlapping records"

$search = Invoke-RestMethod `
    -Uri "${baseUrl}?search=Colombo"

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

$western = Invoke-RestMethod `
    -Uri "${baseUrl}?region=Western"

$wrongRegion = @(
    $western.items | Where-Object {
        $_.region -ne "Western"
    }
)

Assert-Test (
    $western.totalCount -gt 0 -and
    $wrongRegion.Count -eq 0
) "Region filtering"

$offline = Invoke-RestMethod `
    -Uri "${baseUrl}?status=Offline"

$wrongStatus = @(
    $offline.items | Where-Object {
        $_.status -ne "Offline"
    }
)

Assert-Test (
    $offline.totalCount -gt 0 -and
    $wrongStatus.Count -eq 0
) "Status filtering"

Expect-Status {
    Invoke-WebRequest `
        -Uri "${baseUrl}?pageSize=101" `
        -UseBasicParsing
} 400 "Invalid page size rejected"

# Create a unique temporary test record

$code = "TWR-TEST-" + `
    [Guid]::NewGuid().ToString("N").Substring(0, 12)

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

try {
    $created = Invoke-WebRequest `
        -Uri $baseUrl `
        -Method Post `
        -ContentType "application/json" `
        -Body ($body | ConvertTo-Json) `
        -UseBasicParsing

    $tower = $created.Content | ConvertFrom-Json
    $testId = $tower.id

    Assert-Test ($created.StatusCode -eq 201) `
        "POST tower"

    $single = Invoke-RestMethod `
        -Uri "$baseUrl/$testId"

    Assert-Test ($single.towerCode -eq $code) `
        "GET tower by ID"

    Expect-Status {
        Invoke-WebRequest `
            -Uri $baseUrl `
            -Method Post `
            -ContentType "application/json" `
            -Body ($body | ConvertTo-Json) `
            -UseBasicParsing
    } 409 "Duplicate tower rejected"

    $body.status = "Degraded"

    $updated = Invoke-RestMethod `
        -Uri "$baseUrl/$testId" `
        -Method Put `
        -ContentType "application/json" `
        -Body ($body | ConvertTo-Json)

    Assert-Test ($updated.status -eq "Degraded") `
        "PUT tower"

    $body.latitude = 200

    Expect-Status {
        Invoke-WebRequest `
            -Uri "$baseUrl/$testId" `
            -Method Put `
            -ContentType "application/json" `
            -Body ($body | ConvertTo-Json) `
            -UseBasicParsing
    } 400 "Invalid latitude rejected"

    Expect-Status {
        Invoke-WebRequest `
            -Uri "$baseUrl/$testId" `
            -Method Delete `
            -UseBasicParsing
    } 204 "DELETE tower"

    Expect-Status {
        Invoke-WebRequest `
            -Uri "$baseUrl/$testId" `
            -UseBasicParsing
    } 404 "Deleted tower not found"

    $testId = $null
}
finally {
    if ($testId) {
        try {
            Invoke-WebRequest `
                -Uri "$baseUrl/$testId" `
                -Method Delete `
                -UseBasicParsing | Out-Null
        }
        catch {
            if ($null -eq $_.Exception.Response -or
                [int]$_.Exception.Response.StatusCode -ne 404) {
                Write-Warning "Cleanup failed for $code"
            }
        }
    }
}

Write-Host ""
Write-Host "ALL API TESTS PASSED" -ForegroundColor Green