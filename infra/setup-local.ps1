# Bootstrap the host apps and Compose without replacing local credentials.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

foreach ($dir in @('.', 'frontend-react')) {
    $path = Join-Path (Join-Path $root $dir) '.env'
    if (-not (Test-Path -LiteralPath $path)) {
        [IO.File]::Copy("$path.example", $path)
        Write-Host "Created $dir/.env"
    }
}

$api = Join-Path $root 'backend-dotnet/WebApi'
$path = Join-Path $api 'appsettings.json'
if (-not (Test-Path -LiteralPath $path)) {
    $config = Get-Content -LiteralPath (Join-Path $api 'appsettings.example.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $bytes = [byte[]]::new(48)
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    $config.JwtSettings.SecretKey = [Convert]::ToBase64String($bytes)
    $config | ConvertTo-Json -Depth 16 | Out-File -FilePath $path -Encoding utf8 -NoClobber
    Write-Host 'Created backend-dotnet/WebApi/appsettings.json with a random local signing key'
}
Write-Host 'Existing files kept. For custom ports or credentials, check docs/env-and-secrets.md.'
