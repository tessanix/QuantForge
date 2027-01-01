$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../LeanChecks.ps1')
Push-Location $PSScriptRoot
try {
    Initialize-LeanMetadata
    dotnet run --project LeanProof.csproj
    if ($LASTEXITCODE) { throw 'Échec LEAN' }
    Assert-LeanSummary '2198'
} finally {
    Pop-Location
}


