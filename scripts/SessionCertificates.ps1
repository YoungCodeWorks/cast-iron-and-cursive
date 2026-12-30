#requires -Version 7.5
using namespace System.Security.Cryptography
using namespace System.Security.Cryptography.X509Certificates

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-Digest([string]$Text) {
    [Convert]::ToHexString([SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($Text)))
}

function Invoke-RailwayQuery($Query, $Variables) {
    # Railway errors can echo inputs. Never pass the response or request to the log.
    try {
        $body = @{ query = $Query; variables = $Variables } | ConvertTo-Json -Depth 12 -Compress
        $result = Invoke-RestMethod -Method Post -Uri 'https://backboard.railway.com/graphql/v2' -Headers @{
            'Project-Access-Token' = $env:RAILWAY_TOKEN
        } -Body $body -ContentType 'application/json' -TimeoutSec 30 -MaximumRedirection 0
        if (!$result.PSObject.Properties['errors'] -and $result.data) { return $result.data }
    } catch {}
    throw 'Railway request failed. Inspect staged changes and rerun dry-run before proceeding.'
}

function Get-RailwayState {
    $data = Invoke-RailwayQuery @'
query($project:String!, $environment:String!, $api:String!) {
  project(id:$project) { id name }
  environment(id:$environment, projectId:$project) {
    id name projectId configEtag
    variables(first:100) {
      pageInfo { hasNextPage }
      edges { node { id name serviceId isSealed updatedAt } }
    }
  }
  serviceInstance(environmentId:$environment, serviceId:$api) {
    serviceId serviceName environmentId source { repo image }
    domains { customDomains { id } serviceDomains { id } }
    latestDeployment { id status createdAt }
  }
  tcpProxies(environmentId:$environment, serviceId:$api) { id }
  environmentStagedChanges(environmentId:$environment) { id updatedAt status }
}
'@ @{ project = $env:RAILWAY_PROJECT_ID; environment = $env:RAILWAY_ENVIRONMENT_ID; api = $env:RAILWAY_API_ID }
    $environment = $data.environment
    $api = $data.serviceInstance
    $project = 'Cast Iron and Cursive'
    if (!$env:RAILWAY_API_ID -or !$env:RAILWAY_PROJECT_ID -or !$env:RAILWAY_ENVIRONMENT_ID -or
        $data.project.name -cne $project -or $data.project.id -cne $env:RAILWAY_PROJECT_ID -or
        $environment.projectId -cne $data.project.id -or $environment.id -cne $env:RAILWAY_ENVIRONMENT_ID -or
        $environment.name -cne 'production' -or !$environment.configEtag -or
        $api.environmentId -cne $environment.id -or $api.serviceId -cne $env:RAILWAY_API_ID -or
        $api.serviceName -cne 'api' -or $api.source.repo -or $api.source.image -or
        $api.domains.customDomains.Count -or $api.domains.serviceDomains.Count -or $data.tcpProxies.Count) {
        throw 'Expected the pinned project, production environment and private, source-free api.'
    }
    $stage = $data.environmentStagedChanges
    if ($stage.status -cne 'STAGED' -or !$stage.id -or !$stage.updatedAt -or
        $environment.variables.pageInfo.hasNextPage -ne $false -or $null -eq $environment.variables.edges) {
        throw 'Incomplete Railway metadata. Stop and inspect the environment.'
    }

    $slots = @{}
    foreach ($edge in $environment.variables.edges) {
        $v = $edge.node
        if ($v.serviceId -and $v.serviceId -cne $api.serviceId) { continue }
        if ($v.name -notmatch '^(?:(?:ASPNETCORE|DOTNET)_)?SessionKeys(?::|__|$)|^SESSION_(ACTIVE_|ROLLOVER_)') { continue }
        if (!$v.serviceId -or $v.name -cnotmatch '^(SessionKeys__(ActiveCertificate|Certificate[AB])|SESSION_ACTIVE_[AB]|SESSION_ROLLOVER_CONFIRMED)$' -or
            $slots.ContainsKey($v.name) -or !$v.id -or !$v.updatedAt -or $v.isSealed -isnot [bool]) {
            throw 'Legacy, shared, duplicate or unknown session settings. Check recovery before continuing.'
        }
        $slots[$v.name] = $v
    }
    Write-Host "$project / production / api (private)"
    foreach ($name in 'SessionKeys__CertificateA','SessionKeys__CertificateB','SessionKeys__ActiveCertificate','SESSION_ACTIVE_A','SESSION_ACTIVE_B','SESSION_ROLLOVER_CONFIRMED') {
        $v = $slots[$name]
        if (!$v) { Write-Host "$name empty"; continue }
        Write-Host "$name occupied, sealed=$($v.isSealed)"
        if ($v.isSealed -ne ($name -clike 'SessionKeys__Certificate?')) { throw 'Unexpected seal status.' }
    }
    $metadata = @($slots.Keys | Sort-Object | ForEach-Object {
        $v = $slots[$_]
        "$_/$($v.id)/$(([datetimeoffset]$v.updatedAt).UtcTicks)"
    })
    $version = Get-Digest "$($api.serviceId)/$($metadata -join ',')"
    $release = if ($api.latestDeployment) { "$($api.latestDeployment.id)/$($api.latestDeployment.status)" } else { 'none' }
    $revision = Get-Digest "$version/$($environment.configEtag)/$($stage.id)/$(([datetimeoffset]$stage.updatedAt).UtcTicks)/$release"
    return @{ Slots = $slots; Version = $version; Revision = $revision; Deployment = $api.latestDeployment; Release = $release
              Stage = $stage; Etag = $environment.configEtag }
}

function Get-ActiveSlot($State) {
    # Railway exposes names but not individual values. Change the marker with the selector.
    $slots = $State.Slots
    if (!$slots.Count) { return 'none' }
    $active = @('A','B' | Where-Object { $slots["SESSION_ACTIVE_$_"] })
    if ($active.Count -ne 1 -or !$slots['SessionKeys__ActiveCertificate'] -or
        !$slots["SessionKeys__Certificate$active"] -or ($slots['SESSION_ROLLOVER_CONFIRMED'] -and
        (!$slots['SessionKeys__CertificateA'] -or !$slots['SessionKeys__CertificateB']))) {
        throw 'Missing or ambiguous Railway selector metadata. Inspect the API settings.'
    }
    return $active[0]
}

function Get-SessionPlan($State, $Active, $Operation) {
    $deployment = $State.Deployment
    $other = if ($Active -ceq 'A') { 'B' } else { 'A' }
    $slot = "SessionKeys__Certificate$other"
    $plan = @{ Active = $Active; Generate = $null; Remove = $null }
    if ($Operation -ceq 'initialize') {
        if ($deployment) { throw 'Initialize requires an API with no previous deployment.' }
        if ($Active -ceq 'A' -and !$State.Slots['SessionKeys__CertificateB']) { return $null }
        if ($State.Slots.Count) { throw 'Initialize requires empty session settings.' }
        $plan.Active = 'A'
        $plan.Generate = 'A'
        return $plan
    }
    if ($Active -ceq 'none') { throw 'Initialize the empty service first.' }
    if ($Operation -ceq 'preload' -and $State.Slots[$slot]) {
        throw 'Inactive slot occupied. Resume the release or activate after verification.'
    }
    if ($Operation -cne 'preload' -and !$State.Slots[$slot]) { throw 'Both certificates must be installed.' }
    $latest = ($State.Slots.Values | Where-Object name -ne 'SESSION_ROLLOVER_CONFIRMED' |
        ForEach-Object { [datetimeoffset]$_.updatedAt } | Sort-Object -Descending)[0]
    if ($Operation -cne 'rollback' -and (!$deployment -or $deployment.status -cne 'SUCCESS' -or
        [datetimeoffset]$deployment.createdAt -le $latest)) {
        throw 'Release the API successfully with the current settings before proceeding.'
    }
    if ($Operation -ceq 'preload') {
        $plan.Generate = $other
        return $plan
    }
    $preloaded = [datetimeoffset]$State.Slots[$slot].updatedAt -gt [datetimeoffset]$State.Slots['SessionKeys__ActiveCertificate'].updatedAt
    switch -CaseSensitive ($Operation) {
        'activate' {
            if (!$preloaded) { throw 'No pending preload. Verify the current release or explicitly roll back.' }
            $plan.Active = $other
        }
        'rollback' {
            if ($preloaded) { throw 'The preloaded slot has never been active. Keep the current selection.' }
            $plan.Active = $other
        }
        'confirm' {
            if ($preloaded) { throw 'Activate and verify the new key before starting retention.' }
        }
        'retire' {
            $confirmation = $State.Slots['SESSION_ROLLOVER_CONFIRMED']
            if ($preloaded -or !$confirmation) {
                throw 'Confirm the completed rollout and new-key session checks before retirement.'
            }
            $confirmedAt = [datetimeoffset]$confirmation.updatedAt
            if ($confirmedAt -le $latest -or $confirmedAt -gt [datetimeoffset]::UtcNow.AddDays(-30)) {
                throw 'Require 30 days since the verified end of old-key issuance and renewal.'
            }
            $plan.Remove = $other
        }
        default { throw 'Unknown operation.' }
    }
    return $plan
}

function New-SessionCertificate {
    $rsa = [RSA]::Create(3072)
    $bytes = $key = $loaded = $cert = $null
    try {
        $request = [CertificateRequest]::new('CN=Cookbook session keys', $rsa, [HashAlgorithmName]::SHA256, [RSASignaturePadding]::Pkcs1)
        $now = [datetimeoffset]::UtcNow
        $cert = $request.CreateSelfSigned($now.AddMinutes(-5), $now.AddYears(2))
        $bytes = $cert.Export([X509ContentType]::Pfx)
        $loaded = [X509CertificateLoader]::LoadPkcs12($bytes, $null, [X509KeyStorageFlags]::EphemeralKeySet)
        $key = [RSACertificateExtensions]::GetRSAPrivateKey($loaded)
        if (!$key -or !$loaded.Equals($cert)) { throw 'Invalid PFX.' }
        return [Convert]::ToBase64String($bytes)
    } catch {
        throw 'Certificate generation or validation failed. Railway was not changed.'
    } finally {
        if ($bytes) { [CryptographicOperations]::ZeroMemory($bytes) }
        if ($key) { $key.Dispose() }
        if ($loaded) { $loaded.Dispose() }
        if ($cert) { $cert.Dispose() }
        $rsa.Dispose()
    }
}

function Set-SessionVariables($State, $Changes) {
    $id = $env:RAILWAY_ENVIRONMENT_ID
    # A commit includes the entire environment's staging area. Check it only before
    # staging our own patch and never log its contents or request installed values.
    $prior = (Invoke-RailwayQuery @'
query($id:String!) {
  environmentStagedChanges(environmentId:$id) { id updatedAt patch }
}
'@ @{ id = $id }).environmentStagedChanges
    if ($prior.id -cne $State.Stage.id -or $prior.updatedAt -ne $State.Stage.updatedAt -or
        $prior.patch -isnot [System.Management.Automation.PSCustomObject] -or @($prior.patch.PSObject.Properties).Count) {
        throw 'Railway staging area changed or is not empty. Stop before writing.'
    }
    $patch = @{ services = @{ $env:RAILWAY_API_ID = @{ variables = $Changes } } }
    $staged = (Invoke-RailwayQuery @'
mutation($id:String!, $patch:EnvironmentConfig!) {
  environmentStageChanges(environmentId:$id, input:$patch, merge:true) { id updatedAt }
}
'@ @{ id = $id; patch = $patch }).environmentStageChanges

    $pending = Get-RailwayState
    if (!$staged.id -or !$staged.updatedAt -or $pending.Stage.id -cne $staged.id -or
        $pending.Stage.updatedAt -ne $staged.updatedAt -or $pending.Version -cne $State.Version -or
        $pending.Etag -cne $State.Etag -or $pending.Release -cne $State.Release -or $pending.Revision -ceq $State.Revision) {
        throw 'Unexpected staged change. Inspect Railway before committing or discarding.'
    }
    $commit = Invoke-RailwayQuery @'
mutation($id:String!) {
  environmentPatchCommitStaged(environmentId:$id, skipDeploys:true, commitMessage:"Session key maintenance")
}
'@ @{ id = $id }
    if (!$commit.environmentPatchCommitStaged) { throw 'Commit unconfirmed.' }
}

function Invoke-SessionMaintenance {
    $state = Get-RailwayState
    $active = Get-ActiveSlot $state
    Write-Host "Active slot $active"
    $plan = Get-SessionPlan $state $active $env:OPERATION
    if ($null -eq $plan) {
        Write-Host 'Already initialized. A is occupied and sealed, B is empty. No changes.'
        return
    }
    Write-Host "Proposed $env:OPERATION | generate and seal [$($plan.Generate)] | select [$($plan.Active)] | remove [$($plan.Remove)]"
    if ($env:OPERATION -ceq 'confirm') { Write-Host 'Record confirmation in Railway and start or restart the 30-day retention period.' }
    $review = Get-Digest "$env:GITHUB_SHA/$($state.Revision)/$env:OPERATION"
    Write-Host "Latest API deployment $($state.Release) | review digest $review"
    if (!$env:REVIEW_DIGEST) { return }
    if ($review -cne $env:REVIEW_DIGEST) { throw 'Plan changed. Run a fresh dry-run.' }
    if ($env:CHECKS_CONFIRMED -cne 'true') { throw 'Confirm the empty Railway staging area and operation checks before applying.' }

    $changes = @{}
    if ($plan.Generate) {
        $pfx = New-SessionCertificate
        $changes["SessionKeys__Certificate$($plan.Generate)"] = @{ value = $pfx; isSealed = $true; preserveExisting = $true }
    }
    if ($plan.Active -cne $active) {
        $changes['SessionKeys__ActiveCertificate'] = @{ value = $plan.Active; isSealed = $false }
        $changes["SESSION_ACTIVE_$($plan.Active)"] = @{ value = 'true'; isSealed = $false }
        if ($active -cne 'none') { $changes["SESSION_ACTIVE_$active"] = $null }
    }
    if ($plan.Remove) { $changes["SessionKeys__Certificate$($plan.Remove)"] = $null }
    if ($env:OPERATION -ceq 'confirm') {
        $changes['SESSION_ROLLOVER_CONFIRMED'] = @{ value = "$($state.Deployment.id)/$env:GITHUB_RUN_ID"; isSealed = $false }
    } elseif ($state.Slots['SESSION_ROLLOVER_CONFIRMED']) {
        $changes['SESSION_ROLLOVER_CONFIRMED'] = $null
    }
    $before = Get-RailwayState
    if ($before.Revision -cne $state.Revision) { throw 'Configuration changed during review.' }
    Set-SessionVariables $state $changes

    $after = Get-RailwayState
    if ($after.Release -cne $state.Release) { throw 'Unexpected deployment change. Inspect Railway.' }
    foreach ($name in (@($state.Slots.Keys) + @($changes.Keys) + @($after.Slots.Keys) | Sort-Object -Unique)) {
        $old = $state.Slots[$name]
        $new = $after.Slots[$name]
        if (!$changes.ContainsKey($name)) {
            if (($old -or $new) -and (!$old -or !$new -or $old.id -cne $new.id -or $old.updatedAt -ne $new.updatedAt)) {
                throw 'An untouched setting changed. Inspect Railway.'
            }
        } elseif ($null -eq $changes[$name]) {
            if ($new) { throw 'Setting removal unconfirmed.' }
        } elseif (!$new -or ($old -and $old.updatedAt -eq $new.updatedAt)) { throw 'Write unconfirmed.' }
    }
    $active = Get-ActiveSlot $after
    if ($active -cne $plan.Active) { throw 'Unexpected selected slot after commit.' }
    if ($env:OPERATION -ceq 'initialize') {
        # Re-plan against the committed metadata without invoking the write path again.
        if ($null -ne (Get-SessionPlan $after $active 'initialize')) { throw 'Repeat initialization would change the API.' }
        Write-Host 'Rehearsal passed. A is occupied and sealed, B is empty and repeat initialization makes no changes.'
    }
    if ($env:OPERATION -ceq 'confirm') { Write-Host 'Retention started. No release needed.' }
    else { Write-Host 'Verified configuration. No deployment requested. Use the approved API release workflow.' }
}
