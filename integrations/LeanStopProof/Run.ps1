$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../LeanChecks.ps1')
Push-Location $PSScriptRoot
try {
    Initialize-LeanMetadata
    dotnet run --project LeanStopProof.csproj
    if ($LASTEXITCODE) { throw 'Échec LEAN' }
    Assert-LeanSummary '2195.5'
} finally {
    Pop-Location
}
