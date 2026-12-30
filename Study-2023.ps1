#requires -Version 7.1
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet build src/QuantForge.Console --configuration Release --verbosity quiet
    if ($LASTEXITCODE) { throw 'Compilation impossible.' }
    $app = 'src/QuantForge.Console/bin/Release/net10.0/QuantForge.Console.dll'
    $raw = dotnet $app study-2023 configs/orb-v1.json configs/backtest-2023.json configs/universe-2023.json data/2023
    if ($LASTEXITCODE) { throw 'Comparaison interrompue.' }
    $json = $raw -join "`n"
    $runs = $json | ConvertFrom-Json
    if ($runs.Count -ne 35 -or $runs[0].metrics.tradeCount -ne 178 -or
        [decimal]$runs[0].metrics.netUsd -ne -75.340016) {
        throw 'Référence 2023 non reproduite. Contrôler les entrées avant comparaison.'
    }
    foreach ($run in $runs) {
        $net = ($run.days | Measure-Object netUsd -Sum).Sum
        if ($run.days.Count -ne 236 -or [math]::Abs($net - $run.metrics.netUsd) -gt 0.000001) {
            throw 'Incohérence de la courbe journalière.'
        }
    }
    New-Item -ItemType Directory -Force results | Out-Null
    $json | Set-Content results/study-2023.json -Encoding utf8NoBOM
    $template = Get-Content docs/study-template.html -Raw
    $template.Replace('/*DATA*/[]', $json) | Set-Content results/study-2023.html -Encoding utf8NoBOM
    Write-Host '35 scénarios vérifiés. Rapport dans results/study-2023.html'
} finally {
    Pop-Location
}
