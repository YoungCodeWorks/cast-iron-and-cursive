# Add a verified standalone CLI to this PowerShell session only.
$ErrorActionPreference = 'Stop'
if ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64' -or $env:OS -ne 'Windows_NT') {
    throw 'This helper is for Windows x64. Install the Railway CLI for your platform instead.'
}

$version = '5.91.2'
$directory = Join-Path $PSScriptRoot "../artifacts/railway-cli/$version"
$archive = Join-Path $directory 'railway.zip'
$checksum = 'afaa474c8fc029098ff599537d7c5d4a5b9c5bd1b25183ae6ea88dc0c310061c'
if (-not (Test-Path -LiteralPath $archive)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    Invoke-WebRequest -Uri "https://github.com/railwayapp/cli/releases/download/v$version/railway-v$version-x86_64-pc-windows-gnu.zip" -OutFile $archive
}
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $checksum) {
    throw "Railway CLI checksum mismatch. Check the downloaded archive at $archive."
}
Expand-Archive -LiteralPath $archive -DestinationPath $directory -Force
$env:PATH = "$(Resolve-Path -LiteralPath $directory);$env:PATH"
railway --version
