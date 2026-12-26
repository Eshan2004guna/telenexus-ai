$ErrorActionPreference = "Stop"

$baseUrl = "http://127.0.0.1:5080"
$script:passedTests = 0

$admin = $null
$engineer = $null
$viewer = $null
$testId = $null

$testCode = "TWR-RBAC-$([Guid]::NewGuid().ToString('N').Substring(0,12))"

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

function New-RoleLogin {
    param(
        [string]$Email,
        [string]$AccountName
    )

    $password = Read-Host "Enter $AccountName password" -AsSecureString

    try {
        $body = @{
            email = $Email
            password = [System.Net.NetworkCredential]::new("", $password).Password
        } | ConvertTo-Json

        Invoke-RestMethod `
            -Uri "$baseUrl/api/auth/login" `
            -Method Post `
            -ContentType "application/json" `
            -Body $body `
            -ErrorAction Stop
    }
    finally {
        $password.Dispose()

        Remove-Variable password, body -ErrorAction SilentlyContinue
    }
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

try {
    Write-Host ""
    Write-Host "===== TELENEXUS RBAC TESTS =====" -ForegroundColor Cyan

    $admin = New-RoleLogin `
        -Email "admin@telenexus.example" `
        -AccountName "Administrator"

    $engineer = New-RoleLogin `
        -Email "engineer.test@telenexus.example" `
        -AccountName "Network Engineer"

    $viewer = New-RoleLogin `
        -Email "viewer.test@telenexus.example" `
        -AccountName "Viewer"

    Assert-Test (
        $admin.user.roles -contains "SystemAdministrator"
    ) "Administrator role verified"

    Assert-Test (
        $engineer.user.roles -contains "NetworkEngineer"
    ) "Engineer role verified"

    Assert-Test (
        $viewer.user.roles -contains "Viewer"
    ) "Viewer role verified"

    $towerBody = @{
        towerCode = $testCode
        name = "Temporary RBAC Test Tower"
        region = "Western"
        latitude = 6.9
        longitude = 79.8
        technology = "4G"
        status = "Operational"
    }

    # Anonymous access

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers") -eq 401) "Anonymous read rejected"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers" `
        -Method Post `
        -JsonBody $towerBody) -eq 401) "Anonymous create rejected"

    # Read permissions

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers" `
        -AccessToken $admin.accessToken) -eq 200) "Administrator read allowed"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers" `
        -AccessToken $engineer.accessToken) -eq 200) "Engineer read allowed"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers" `
        -AccessToken $viewer.accessToken) -eq 200) "Viewer read allowed"

    # Engineer create permission

    $created = Invoke-WebRequest `
        -Uri "$baseUrl/api/towers" `
        -Method Post `
        -Headers @{
            Authorization = "Bearer $($engineer.accessToken)"
        } `
        -ContentType "application/json" `
        -Body ($towerBody | ConvertTo-Json) `
        -UseBasicParsing `
        -ErrorAction Stop

    $testTower = $created.Content | ConvertFrom-Json

    $testId = $testTower.id

    Assert-Test (
        $created.StatusCode -eq 201 -and $testId
    ) "Engineer create allowed"

    Write-Host "Temporary tower: $testCode"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers/$testId" `
        -AccessToken $viewer.accessToken) -eq 200) "Viewer can read tower details"

    # Viewer write/delete restrictions

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers" `
        -Method Post `
        -AccessToken $viewer.accessToken `
        -JsonBody $towerBody) -eq 403) "Viewer create forbidden"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers/$testId" `
        -Method Put `
        -AccessToken $viewer.accessToken `
        -JsonBody $towerBody) -eq 403) "Viewer update forbidden"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers/$testId" `
        -Method Delete `
        -AccessToken $viewer.accessToken) -eq 403) "Viewer delete forbidden"

    # Engineer update permission

    $updatedBody = $towerBody.Clone()

    $updatedBody.status = "Degraded"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers/$testId" `
        -Method Put `
        -AccessToken $engineer.accessToken `
        -JsonBody $updatedBody) -eq 200) "Engineer update allowed"

    $updatedTower = Invoke-RestMethod `
        -Uri "$baseUrl/api/towers/$testId" `
        -Headers @{
            Authorization = "Bearer $($engineer.accessToken)"
        } `
        -ErrorAction Stop

    Assert-Test (
        $updatedTower.status -eq "Degraded"
    ) "Engineer update persisted"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers/$testId" `
        -Method Delete `
        -AccessToken $engineer.accessToken) -eq 403) "Engineer delete forbidden"

    # Administrator write/delete permissions

    $updatedBody.status = "Operational"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers/$testId" `
        -Method Put `
        -AccessToken $admin.accessToken `
        -JsonBody $updatedBody) -eq 200) "Administrator update allowed"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers/$testId" `
        -Method Delete `
        -AccessToken $admin.accessToken) -eq 204) "Administrator delete allowed"

    Assert-Test ((Get-ApiStatus `
        -Path "/api/towers/$testId" `
        -AccessToken $admin.accessToken) -eq 404) "Deleted test tower not found"

    Write-Host ""
    Write-Host "===== RBAC TEST SUMMARY =====" -ForegroundColor Cyan

    Write-Host "Passed: $script:passedTests" -ForegroundColor Green

    Write-Host "ALL RBAC TESTS PASSED" -ForegroundColor Green
}
finally {
    # Clean up temporary test tower if any test fails.

    if ($null -ne $admin -and $admin.accessToken) {
        try {
            $encodedCode = [Uri]::EscapeDataString($testCode)

            $remaining = Invoke-RestMethod `
                -Uri "$baseUrl/api/towers?search=$encodedCode" `
                -Headers @{
                    Authorization = "Bearer $($admin.accessToken)"
                } `
                -ErrorAction Stop

            foreach ($tower in $remaining.items) {
                if ($tower.towerCode -eq $testCode) {
                    $null = Get-ApiStatus `
                        -Path "/api/towers/$($tower.id)" `
                        -Method Delete `
                        -AccessToken $admin.accessToken
                }
            }
        }
        catch {
            Write-Warning "Automatic test tower cleanup could not complete."
        }
    }

    # Logout all test sessions.

    foreach ($session in @($admin, $engineer, $viewer)) {
        if ($null -ne $session -and $session.accessToken) {
            try {
                $null = Get-ApiStatus `
                    -Path "/api/auth/logout" `
                    -Method Post `
                    -AccessToken $session.accessToken
            }
            catch {
                Write-Warning "Automatic test session logout could not complete."
            }
        }
    }

    Remove-Variable admin, engineer, viewer, session -ErrorAction SilentlyContinue
}