[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../src/CastIronAndCursive.Web'
$issuer = dotnet user-secrets list --project $project | ForEach-Object {
    if ($_ -match '^Authentication:Descope:Issuer = https://api\.descope\.com/(P[a-z0-9_-]+)$') {
        $Matches[1]
    }
}
if ($LASTEXITCODE -ne 0 -or !$issuer) {
    throw 'Configure your local preview first with Set-DescopePreview.ps1.'
}
Write-Host "Use a management key scoped only to the non-production Descope project $issuer."
$secret = Read-Host 'Non-production Descope management key' -AsSecureString
try {
    if (!$secret.Length) { throw 'A management key is required.' }
    $env:DESCOPE_PROJECT_ID = $issuer
    $env:DESCOPE_MANAGEMENT_KEY = [System.Net.NetworkCredential]::new('', $secret).Password
} finally {
    $secret.Dispose()
}
Write-Host 'Descope management variables set for this PowerShell session. Start Aspire or run the test code helper here.'
