# Offline transport doubles. No GitHub or Railway credentials or network required.
. "$PSScriptRoot/SessionCertificates.ps1"
$env:RAILWAY_PROJECT_ID = 'test-project'
$env:RAILWAY_ENVIRONMENT_ID = 'test-environment'
$env:RAILWAY_API_ID = 'test-api'
$env:GITHUB_SHA = 'test-sha'
$env:GITHUB_RUN_ID = '123'
$env:CHECKS_CONFIRMED = 'true'
$script:generated = 0
$script:slots = @{}
$script:pending = $null
$script:clock = [datetimeoffset]::UtcNow.AddDays(-60)
$script:deployment = $null
$script:interrupt = $false
$script:stage = @{ id = 'stage'; updatedAt = $clock; status = 'STAGED' }
$script:project = @{ id = 'test-project'; name = 'Cast Iron and Cursive' }

function gh { throw 'Certificate operations must not call GitHub.' }

function Invoke-RailwayQuery($Query, $Variables) {
    if ($Query.StartsWith('query') -and $Query.Contains('id updatedAt patch')) {
        $prior = $stage.Clone()
        $prior.patch = [pscustomobject]($script:pending ?? @{})
        return @{ environmentStagedChanges = $prior }
    }
    if ($Query.StartsWith('query')) {
        if ($Query -match '\b(value|config|patch|variablesForServiceDeployment)\b') { throw 'Value requested.' }
        return @{
            project = $project
            environment = @{
                id = 'test-environment'; projectId = 'test-project'; name = 'production'; configEtag = $clock.UtcTicks
                variables = @{ pageInfo = @{ hasNextPage = $false }; edges = @($slots.Values | ForEach-Object { @{ node = $_ } }) }
            }
            serviceInstance = @{
                serviceId = 'test-api'; serviceName = 'api'; environmentId = 'test-environment'
                source = @{ repo = $null; image = $null }; latestDeployment = $deployment
                domains = @{ customDomains = @(); serviceDomains = @() }
            }
            tcpProxies = @(); environmentStagedChanges = $stage.Clone()
        }
    }
    if ($Query.Contains('environmentStageChanges')) {
        if ($script:pending) { throw 'Unexpected second stage.' }
        $script:pending = $Variables.patch.services['test-api'].variables
        foreach ($name in $script:pending.Keys) {
            if ($name -like 'SessionKeys__Certificate?' -and $script:pending[$name]) {
                if ($slots[$name] -or !$script:pending[$name].isSealed -or !$script:pending[$name].preserveExisting -or
                    !$script:pending[$name].value) { throw 'Unprotected write.' }
                $script:generated++
            }
        }
        $stage.updatedAt = $clock.AddSeconds(1)
        return @{ environmentStageChanges = $stage.Clone() }
    }
    if (!$Query.Contains('skipDeploys:true')) { throw 'Unexpected deployment.' }
    if ($interrupt) { throw 'Interrupted commit.' }
    $script:clock = $clock.AddMinutes(1)
    foreach ($name in $script:pending.Keys) {
        if ($null -eq $script:pending[$name]) { $slots.Remove($name); continue }
        $slots[$name] = @{ id = $name; name = $name; serviceId = 'test-api'; updatedAt = $clock; isSealed = $script:pending[$name].isSealed }
        if ($name -eq 'SessionKeys__ActiveCertificate') { $script:selection = $script:pending[$name].value }
    }
    $script:pending = $null
    return @{ environmentPatchCommitStaged = 'ok' }
}

function Invoke-TestOperation($Operation) {
    $env:OPERATION = $Operation
    $env:REVIEW_DIGEST = ''
    $output = Invoke-SessionMaintenance 6>&1 | Out-String -Width 512
    if ($output -notmatch 'review digest ([A-F0-9]{64})') { throw 'Expected dry-run digest.' }
    $env:REVIEW_DIGEST = $Matches[1]
    $output = Invoke-SessionMaintenance 6>&1 | Out-String -Width 512
    if ($output -match '[A-Za-z0-9+/]{100,}' -or !$slots["SESSION_ACTIVE_$selection"]) { throw 'Unsafe output or wrong active slot.' }
    if ($Operation -eq 'initialize' -and $output -notmatch 'Rehearsal passed') { throw 'Missing rehearsal result.' }
}

function Assert-Stopped($Operation, $Reason) {
    try { Invoke-TestOperation $Operation }
    catch { if ($_.Exception.Message -like "*$Reason*") { return }; throw }
    throw "Expected $Operation to stop for $Reason."
}

function Set-TestDeployment($Status = 'SUCCESS') {
    $script:deployment = @{ id = 'release'; status = $Status; createdAt = $clock.AddSeconds(10) }
}

$project.name = 'Wrong project'
Assert-Stopped initialize 'pinned project'
$project.name = 'Cast Iron and Cursive'
Set-TestDeployment
Assert-Stopped initialize 'no previous deployment'
$deployment = $null
$env:CHECKS_CONFIRMED = 'false'
Assert-Stopped initialize 'Confirm the empty'
$env:CHECKS_CONFIRMED = 'true'
$slots['SessionKeys__Certificate'] = @{ name = 'SessionKeys__Certificate'; serviceId = 'test-api' }
Assert-Stopped initialize 'Legacy'
$slots.Clear()

$script:pending = @{ services = @{ frontend = @{ replicas = 2 } } }
Assert-Stopped initialize 'not empty'
if ($generated -or $slots.Count -or !$script:pending.services.frontend) { throw 'Unrelated changes affected.' }
$script:pending = $null
Invoke-TestOperation initialize
$initialized = $clock
$repeat = Invoke-SessionMaintenance 6>&1 | Out-String
if ($repeat -notmatch 'Already initialized' -or $clock -ne $initialized -or $generated -ne 1 -or
    $slots.Count -ne 3 -or $selection -cne 'A' -or $script:pending -or $deployment) {
    throw 'Initialization was not idempotent.'
}
$slots['SessionKeys__CertificateA'].isSealed = $false
Assert-Stopped initialize 'seal status'
$slots['SessionKeys__CertificateA'].isSealed = $true
$marker = $slots['SESSION_ACTIVE_A']
$slots.Remove('SESSION_ACTIVE_A')
Assert-Stopped preload 'ambiguous'
$slots['SESSION_ACTIVE_A'] = $marker
$slots['SESSION_ACTIVE_B'] = $marker.Clone()
$slots['SESSION_ACTIVE_B'].name = 'SESSION_ACTIVE_B'
Assert-Stopped preload 'ambiguous'
$slots.Remove('SESSION_ACTIVE_B')
Write-Host 'PASS  Initialize sealed A once. Reject unsealed or ambiguous settings.'
Set-TestDeployment
$interrupt = $true
Assert-Stopped preload 'Interrupted commit'
if (!$script:pending -or $slots.Count -ne 3) { throw 'Missing interrupted state.' }
$interrupt = $false
Assert-Stopped preload 'not empty'
$script:pending = $null # Simulate operator discarding the uncommitted rehearsal patch.
$stage.updatedAt = $clock
Write-Host 'PASS  Interrupted preload blocks retry while changes are staged.'
foreach ($next in 'B','A') {
    Invoke-TestOperation preload
    Assert-Stopped preload 'occupied'
    Assert-Stopped activate 'Release the API'
    Set-TestDeployment FAILED
    Assert-Stopped activate 'Release the API'
    Assert-Stopped rollback 'never been active'
    Set-TestDeployment
    Assert-Stopped retire 'Confirm the completed rollout'
    Assert-Stopped confirm 'Activate and verify'
    Invoke-TestOperation activate
    if ($selection -ne $next) { throw 'Wrong selection.' }
    Assert-Stopped confirm 'Release the API'
    Set-TestDeployment
    Assert-Stopped activate 'pending preload'
    Assert-Stopped retire 'Confirm the completed rollout'
    Invoke-TestOperation confirm
    if (!$slots['SESSION_ROLLOVER_CONFIRMED']) { throw 'Missing Railway confirmation.' }
    $old = $slots['SESSION_ROLLOVER_CONFIRMED'].updatedAt
    $slots['SESSION_ROLLOVER_CONFIRMED'].updatedAt = [datetimeoffset]::UtcNow.AddDays(-29)
    Assert-Stopped retire '30 days'
    $slots['SESSION_ROLLOVER_CONFIRMED'].updatedAt = $old
    Invoke-TestOperation retire
    Set-TestDeployment
    Write-Host "PASS  Rotate to $next. Require successful releases and 30 days after confirmation."
}
Invoke-TestOperation preload
Set-TestDeployment
Invoke-TestOperation activate
Set-TestDeployment FAILED
Invoke-TestOperation rollback
if ($selection -ne 'A' -or $slots.Count -ne 4 -or $generated -ne 5) { throw 'Incorrect rollback or unexpected issuance.' }
Set-TestDeployment
Invoke-TestOperation confirm
Invoke-TestOperation rollback
if ($selection -ne 'B' -or $slots.Count -ne 4 -or $slots['SESSION_ROLLOVER_CONFIRMED']) { throw 'Stale confirmation after rollback.' }
Set-TestDeployment
Assert-Stopped retire 'Confirm the completed rollout'
Write-Host 'PASS  Rollback keeps both certificates and clears prior confirmation.'
Write-Host 'Session certificate rehearsal passed.'
