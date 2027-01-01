#requires -Version 7.1
param([ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Name = 'study-2023')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../sharedScripts/StudyOutputs.ps1')
Push-Location (Get-QuantForgeRoot)
try {
    Assert-NewStudyFiles @("results/$Name.json", "results/$Name.html")
    dotnet build src/QuantForge.Console -m:1 --configuration Release --verbosity quiet
    if ($LASTEXITCODE) { throw 'Compilation impossible.' }
    $app = 'src/QuantForge.Console/bin/Release/net10.0/QuantForge.Console.dll'
    $raw = dotnet $app experiment-run configs/orb/experimentDefinitions/experiment-study-2023.json
    if ($LASTEXITCODE) { throw 'Comparaison interrompue.' }
    $json = $raw -join "`n"
    $runs = $json | ConvertFrom-Json
    if ($runs.Count -ne 35) { throw 'Nombre de scénarios incorrect.' }
    Assert-StudyReference $app $runs[0].metrics
    foreach ($run in $runs) {
        $net = ($run.days | Measure-Object netUsd -Sum).Sum
        if ($run.days.Count -ne 236 -or [math]::Abs($net - $run.metrics.netUsd) -gt 0.000001) {
            throw 'Incohérence de la courbe journalière.'
        }
    }
    New-Item -ItemType Directory -Force results | Out-Null
    Publish-AnnualStudy "results/$Name" $json
    Write-Host "35 scénarios vérifiés. Rapport dans results/$Name.html"
} finally {
    Pop-Location
}
