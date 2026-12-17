[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",

    [ValidateRange(1, 65535)]
    [int]$Port = 8090
)

$ErrorActionPreference = "Stop"

$projects = @(
    Get-ChildItem `
        -LiteralPath $PSScriptRoot `
        -Filter "*.csproj" `
        -File
)

if ($projects.Count -ne 1) {
    throw "Expected exactly one project file in $PSScriptRoot"
}

$project = $projects[0].FullName

Write-Host "`n=== Publishing Browser Game ===" -ForegroundColor Cyan

& dotnet publish $project -c $Configuration

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

$site = Join-Path `
    $PSScriptRoot `
    "bin\$Configuration\net8.0\publish\wwwroot"

if (-not (Test-Path -LiteralPath $site -PathType Container)) {
    throw "Published wwwroot not found: $site"
}

# Copy published game assets into the HTTP server root.
$publishRoot = Split-Path -Parent $site
$publishAssets = Join-Path $publishRoot "Assets"
$siteAssets = Join-Path $site "Assets"

if (-not (Test-Path -LiteralPath $publishAssets -PathType Container)) {
    throw "Published game assets not found: $publishAssets"
}

New-Item -ItemType Directory -Path $siteAssets -Force | Out-Null

Get-ChildItem -LiteralPath $publishAssets -Force |
    Copy-Item -Destination $siteAssets -Recurse -Force

Write-Host "Game assets copied into wwwroot." -ForegroundColor Green

$requiredFiles = @(
    "index.html",
    "main.js",
    "_framework/dotnet.js",
    "_framework/dotnet.native.wasm",
    "_content/Engine.Graphics.WebGL/webgl.js",
    "_content/Engine.Hosting.Browser/browser-input.js"
)

Write-Host "`n=== Checking published files ===" -ForegroundColor Cyan

$check = foreach ($file in $requiredFiles) {
    [PSCustomObject]@{
        File   = $file
        Exists = Test-Path -LiteralPath (Join-Path $site $file)
    }
}

$check | Format-Table -AutoSize

$missing = @($check | Where-Object { -not $_.Exists })

if ($missing.Count -gt 0) {
    throw "Published site is incomplete. Missing files: $($missing.File -join ', ')"
}

Write-Host "`n=== Starting HTTP server ===" -ForegroundColor Cyan
Write-Host "URL: http://localhost:$Port/"
Write-Host "Root: $site"
Write-Host "Press Ctrl+C to stop the server.`n"

$previousPreference = $ErrorActionPreference
$ErrorActionPreference = "Continue"

try {
    if (Get-Command py -ErrorAction SilentlyContinue) {
        py -m http.server $Port --directory $site
    }
    elseif (Get-Command python -ErrorAction SilentlyContinue) {
        python -m http.server $Port --directory $site
    }
    else {
        throw "Python launcher not found. Install Python or add it to PATH."
    }
}
finally {
    $ErrorActionPreference = $previousPreference
}
