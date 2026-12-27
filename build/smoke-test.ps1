# Starts the game with --smoke-test and checks both the exit code and the startup log entry.
param(
    [Parameter(Mandatory)][string]$Command,
    [string[]]$Arguments = @()
)

$ErrorActionPreference = 'Stop'
$watch = [Diagnostics.Stopwatch]::StartNew()
$output = & $Command @Arguments '--' '--smoke-test' 2>&1 | Out-String
$exitCode = $LASTEXITCODE
Write-Host $output
if ($exitCode -ne 0) { throw "Smoke test failed with exit code $exitCode." }
if ($output -notmatch 'Game started\.') { throw 'Smoke test failed: the game did not report its start.' }
Write-Host "Smoke test passed in $($watch.ElapsedMilliseconds) ms."
