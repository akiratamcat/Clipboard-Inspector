<#
.SYNOPSIS
    Builds, tests and optionally publishes Clipboard Inspector.

.EXAMPLE
    ./scripts/build.ps1                         # restore, build, test
    ./scripts/build.ps1 -Coverage               # also collect code coverage
    ./scripts/build.ps1 -Publish -Runtime win-x64
    ./scripts/build.ps1 -RequireClipboard       # fail (instead of skip) clipboard tests when the clipboard is not accessible
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$SkipTests,
    [switch]$Coverage,
    [switch]$RequireClipboard,
    [switch]$Publish,
    [string[]]$Runtime = @('win-x64')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $root 'ClipboardInspector.slnx'
$artifacts = Join-Path $root 'artifacts'

function Invoke-Step([string]$Name, [scriptblock]$Action) {
    Write-Host "==> $Name" -ForegroundColor Cyan
    & $Action
    if ($LASTEXITCODE -ne 0) { throw "$Name failed (exit code $LASTEXITCODE)." }
}

Invoke-Step 'Restore' { dotnet restore $solution }
Invoke-Step 'Build' { dotnet build $solution --configuration $Configuration --no-restore }

if (-not $SkipTests) {
    if ($RequireClipboard) { $env:CLIPBOARD_TESTS_REQUIRED = '1' }
    $testArgs = @('test', $solution, '--configuration', $Configuration, '--no-build',
        '--results-directory', (Join-Path $artifacts 'TestResults'), '--logger', 'trx')
    if ($Coverage) { $testArgs += @('--collect', 'XPlat Code Coverage') }
    Invoke-Step 'Test' { dotnet @testArgs }
}

if ($Publish) {
    foreach ($rid in $Runtime) {
        $out = Join-Path $artifacts "publish/$rid"
        Invoke-Step "Publish $rid" {
            dotnet publish (Join-Path $root 'src/ClipboardInspector.App/ClipboardInspector.App.csproj') `
                --configuration $Configuration --runtime $rid --self-contained true `
                -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none `
                --output $out
        }
        Write-Host "Published: $out" -ForegroundColor Green
    }
}
