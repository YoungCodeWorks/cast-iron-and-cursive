[CmdletBinding(DefaultParameterSetName = 'Saved')]
param(
    [Parameter(ParameterSetName = 'Disable')][switch]$Disable,
    [Parameter(ParameterSetName = 'Saved')][switch]$UseSavedProject
)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../src/CastIronAndCursive.Web'
$prefix = 'Authentication:Descope'

if ($Disable) {
    foreach ($key in 'Enabled', 'ClientSecret', 'ClientId', 'Issuer') {
        dotnet user-secrets remove "${prefix}:$key" --project $project
        if ($LASTEXITCODE -ne 0) { throw "Could not remove $key." }
    }
    Write-Host 'Descope preview settings removed. Restart Aspire.'
    return
}

if ($UseSavedProject) {
    $saved = @{}
    dotnet user-secrets list --project $project | ForEach-Object {
        if ($_ -match '^Authentication:Descope:(Issuer|ClientId) = (.+)$') {
            $saved[$Matches[1]] = $Matches[2]
        }
    }
    if ($LASTEXITCODE -ne 0 -or !$saved.Issuer -or !$saved.ClientId) {
        throw 'No saved Descope project found. Run this script without -UseSavedProject to configure one.'
    }
    $issuer = $saved.Issuer
    $clientId = $saved.ClientId
    Write-Host "Using local Descope issuer $issuer"
} else {
    $issuer = (Read-Host 'Descope Issuer URL').Trim().TrimEnd('/')
    $clientId = (Read-Host 'OIDC Client ID').Trim()
}
if ($issuer -notmatch '^https://[a-z0-9.-]+\.descope\.com/[a-z0-9_-]+$') {
    throw 'Paste the Issuer URL including the project ID, for example https://api.descope.com/<project-id>.'
}
if (!$clientId) { throw 'A Client ID is required.' }
$secret = Read-Host 'OIDC Client Secret' -AsSecureString
try {
    if (!$secret.Length) { throw 'A Client Secret is required.' }
    @{
        "${prefix}:Enabled" = 'true'
        "${prefix}:Issuer" = $issuer
        "${prefix}:ClientId" = $clientId
        "${prefix}:ClientSecret" = [System.Net.NetworkCredential]::new('', $secret).Password
    } | ConvertTo-Json -Compress | dotnet user-secrets set --project $project
    if ($LASTEXITCODE -ne 0) { throw 'Could not save the Descope preview settings.' }
} finally {
    $secret.Dispose()
}
Write-Host 'Start Aspire with DESCOPE_MANAGEMENT_KEY set. Check the descope-callback resource for the redirect URL.'
