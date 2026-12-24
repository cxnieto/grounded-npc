# Bakes the scene, runs the tests and builds the game. Close the project in Unity first.
# .\build.ps1            everything
# .\build.ps1 -Measure   also measures the frame cost of the build
param([switch]$Measure, [string]$Unity)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$version = (Select-String ProjectSettings/ProjectVersion.txt -Pattern '^m_EditorVersion: (.+)$').Matches[0].Groups[1].Value
if (-not $Unity) { $Unity = "$env:ProgramFiles\Unity\Hub\Editor\$version\Editor\Unity.exe" }
if (-not (Test-Path $Unity)) { throw "Unity $version isn't in $Unity. Pass its path with -Unity." }
New-Item -ItemType Directory -Force Builds | Out-Null

function Invoke-Unity([string]$Name, [string[]]$Options) {
    Write-Host "$Name..."
    $log = "Builds\$Name.log"
    $run = Start-Process $Unity (@('-batchmode', '-projectPath', "`"$PSScriptRoot`"", '-logFile', $log) + $Options) -Wait -PassThru
    if ($run.ExitCode -ne 0) { Get-Content $log -Tail 40; throw "$Name failed. The whole log is in $log" }
}

Invoke-Unity 'bake' @('-quit', '-executeMethod', 'DinerBake.Bake')
Invoke-Unity 'tests' @('-runTests', '-testPlatform', 'EditMode', '-testResults', "`"$PSScriptRoot\Builds\tests.xml`"")
$tests = ([xml](Get-Content Builds/tests.xml)).'test-run'
Write-Host "Tests: $($tests.passed) of $($tests.total)"
Invoke-Unity 'build' @('-quit', '-executeMethod', 'DinerBake.Build')
Select-String Builds/build.log -Pattern '^Build Succeeded' | ForEach-Object Line

if ($Measure) {
    $out = "$PSScriptRoot\bench\results\frames.json"
    New-Item -ItemType Directory -Force bench/results | Out-Null
    Start-Process Builds\Windows\GroundedNpc.exe @('-probe', "`"$out`"") -Wait
    (Get-Content $out | ConvertFrom-Json).rows | ForEach-Object { "{0} characters: {1} ms at p50, {2} ms at p95" -f $_.npcs, $_.package_ms.p50, $_.package_ms.p95 }
}
