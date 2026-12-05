$ErrorActionPreference = "Stop"

$gateway = "http://localhost:8080"
$consul = "http://localhost:8500"

function Get-HealthyProducts {
    $raw = & curl.exe -fsS "$consul/v1/health/service/ProductService?passing=true"
    if ($LASTEXITCODE -ne 0) {
        throw "Could not query Consul health API."
    }
    return $raw | ConvertFrom-Json
}

for ($attempt = 0; $attempt -lt 60; $attempt++) {
    try {
        Invoke-RestMethod "$gateway/health" | Out-Null
        break
    }
    catch {
        if ($attempt -eq 59) {
            throw "Gateway did not become healthy. Start the stack with docker compose up --build."
        }
        Start-Sleep -Seconds 2
    }
}

$initialInstances = Get-HealthyProducts
if ($initialInstances.Count -ne 2) {
    throw "Expected two healthy ProductService Consul instances; found $($initialInstances.Count)."
}

$observedInstances = [System.Collections.Generic.HashSet[string]]::new()
for ($request = 0; $request -lt 10; $request++) {
    $response = Invoke-WebRequest -UseBasicParsing "$gateway/api/products"
    if ($response.StatusCode -ne 200) {
        throw "Gateway Product route returned HTTP $($response.StatusCode)."
    }
    [void]$observedInstances.Add([string]$response.Headers["X-Service-Instance"])
}

if ($observedInstances.Count -ne 2) {
    throw "Expected Round Robin responses from both instances, observed: $($observedInstances -join ', ')."
}
Write-Host "Gateway routing and Round Robin passed: $($observedInstances -join ', ')."

$stopped = $false
try {
    docker compose stop product-service-2
    if ($LASTEXITCODE -ne 0) { throw "Could not stop product-service-2." }
    $stopped = $true

    $singleInstanceReady = $false
    for ($attempt = 0; $attempt -lt 30; $attempt++) {
        if ((Get-HealthyProducts).Count -eq 1) {
            $singleInstanceReady = $true
            break
        }
        Start-Sleep -Seconds 2
    }
    if (-not $singleInstanceReady) {
        throw "Consul did not remove the stopped instance from passing health results."
    }
    Start-Sleep -Seconds 4

    for ($request = 0; $request -lt 4; $request++) {
        $response = Invoke-WebRequest -UseBasicParsing "$gateway/api/products"
        if ($response.StatusCode -ne 200 -or $response.Headers["X-Service-Instance"] -ne "product-1") {
            throw "Gateway did not route exclusively to the remaining healthy Product instance."
        }
    }
    Write-Host "Unhealthy-instance exclusion passed."
}
finally {
    if ($stopped) {
        docker compose start product-service-2
        if ($LASTEXITCODE -ne 0) { throw "Could not restart product-service-2." }
    }
}
