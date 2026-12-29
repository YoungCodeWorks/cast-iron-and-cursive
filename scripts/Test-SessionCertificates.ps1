# Offline transport doubles. No GitHub or Railway credentials or network required.
. "$PSScriptRoot/SessionCertificates.ps1"
$env:RAILWAY_PROJECT_ID = 'test-project'
$env:RAILWAY_ENVIRONMENT_ID = 'test-environment'
$env:RAILWAY_API_ID = 'test-api'
$env:GITHUB_SHA = 'test-sha'
$env:GITHUB_REPOSITORY = 'test/repo'
$env:SESSION_ENVIRONMENT = 'railway-plan'
$env:CHECKS_CONFIRMED = 'true'
$script:LASTEXITCODE = 0
$script:receipt = 'EMPTY'
$script:backups = @{}
$script:slots = @{}
$script:pending = $null
$script:clock = [datetimeoffset]::UtcNow.AddDays(-60)
$script:deployment = $null
$script:rejectBackup = $false
$script:interrupt = $false
$script:stage = @{ id = 'stage'; updatedAt = $clock; status = 'STAGED' }
$script:project = @{ id = 'test-project'; name = 'Cast Iron and Cursive' }

function gh {
    $script:LASTEXITCODE = 0
    if ($args[0] -eq 'secret') {
        if ($args[-1] -cne $env:SESSION_ENVIRONMENT) { throw 'Wrong backup environment.' }
        if ($rejectBackup) { $script:LASTEXITCODE = 1; return }
        $script:backups.Add($args[2], (Get-Digest ($input | Out-String).Trim()))
    } elseif ($args[1] -eq '--paginate') {
        return $backups.Keys
    } elseif ($args[1] -eq '--method') {
        $script:receipt = $args[-1].Substring('value='.Length)
    } elseif ($args[1] -like '*/variables/SESSION_KEY_STATE') { return $script:receipt }
    elseif ($args[1] -like '*/secrets/*') {
        $name = $args[1].Split('/')[-1]
        if ($backups.ContainsKey($name)) { return $name }
    } else { throw 'Unknown GitHub operation.' }
}

function Invoke-RailwayQuery($Query, $Variables) {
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
                    $backups.Values -notcontains (Get-Digest $script:pending[$name].value)) { throw 'Unprotected write.' }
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
    if ($output -match '[A-Za-z0-9+/]{100,}' -or !$receipt.StartsWith($selection + '_')) { throw 'Unsafe output or wrong active slot.' }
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
$rejectBackup = $true
Assert-Stopped initialize 'backup failed'
if ($slots.Count -or $script:pending) { throw 'Railway changed after failed backup.' }
$rejectBackup = $false
Invoke-TestOperation initialize
$initialized = $receipt
$repeat = Invoke-SessionMaintenance 6>&1 | Out-String
if ($repeat -notmatch 'Already initialized' -or $receipt -cne $initialized -or $backups.Count -ne 1 -or
    $slots.Count -ne 2 -or $selection -cne 'A' -or $script:pending -or $deployment) {
    throw 'Initialization was not idempotent.'
}
$slots['SessionKeys__CertificateA'].isSealed = $false
Assert-Stopped initialize 'seal status'
$slots['SessionKeys__CertificateA'].isSealed = $true
$slots['SessionKeys__CertificateA'].id = 'edited'
Assert-Stopped preload 'stale selector'
$slots['SessionKeys__CertificateA'].id = 'SessionKeys__CertificateA'
Set-TestDeployment
$interrupt = $true
Assert-Stopped preload 'Interrupted commit'
if (!$script:pending -or $slots.Count -ne 2) { throw 'Missing interrupted state.' }
$interrupt = $false
$script:pending = $null # Simulate operator discarding the uncommitted rehearsal patch.
$stage.updatedAt = $clock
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
    $beforeConfirmation = $clock
    Invoke-TestOperation confirm
    if ($clock -ne $beforeConfirmation) { throw 'Confirmation changed Railway.' }
    Assert-Stopped retire '30 days'
    # Simulate the same confirmation on a service that completed rollover over a month ago.
    $receipt = $receipt -replace '_[0-9]+$', "_$($clock.AddDays(1).ToUnixTimeMilliseconds())"
    Invoke-TestOperation retire
    Set-TestDeployment
}
Invoke-TestOperation preload
Set-TestDeployment
Invoke-TestOperation activate
Set-TestDeployment FAILED
Invoke-TestOperation rollback
if ($selection -ne 'A' -or $slots.Count -ne 3 -or $backups.Count -ne 5) { throw 'Incorrect rollback or backup loss.' }
Write-Host 'Session certificate rehearsal passed.'
