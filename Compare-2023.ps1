#requires -Version 7.1
param([string]$Plans = 'configs/strategies-2023.json',
      [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Name = 'families-2023')
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet build src/QuantForge.Console --configuration Release --verbosity quiet
    if ($LASTEXITCODE) { throw 'Compilation impossible.' }
    $app = 'src/QuantForge.Console/bin/Release/net10.0/QuantForge.Console.dll'
    $raw = dotnet $app compare-2023 configs/orb-v1.json configs/backtest-2023.json configs/universe-2023.json data/2023 $Plans
    if ($LASTEXITCODE) { throw 'Comparaison interrompue.' }
    $json = $raw -join "`n"
    $runs = $json | ConvertFrom-Json
    if ($runs[0].report.metrics.tradeCount -ne 178 -or [decimal]$runs[0].report.metrics.netUsd -ne -75.340016) {
        throw 'Résultat ORB de référence non reproduit.'
    }

    $summaries = foreach ($run in $runs) {
        $plan = $run.plan
        $report = $run.report
        $family = 'ORB'
        $title = 'ORB V1'
        if ($plan) {
            $family = $plan.strategy
            $label = if ($family -eq 'VwapMeanReversion') {
                @('VWAP 0,50 %', 'VWAP 0,25 %', 'VWAP 0,75 %')[$plan.variant]
            } else {
                @('Repli EMA 9', 'Repli EMA 20', 'Repli EMA 9 + volume')[$plan.variant]
            }
            $title = "$label · $($plan.entryStart.Substring(0,5))–$($plan.entryEnd.Substring(0,5))"
        }
        $lock = $null
        $exits = @{}
        $days = foreach ($session in $report.sessions) {
            if (!$lock -and $session.events.detail -contains 'DrawdownLimit') { $lock = $session.date }
            foreach ($trade in $session.trades) { $exits[$trade.reason]++ }
            [pscustomobject]@{date=$session.date; netUsd=$session.netUsd; trades=$session.trades.Count}
        }
        if ($days.Count -ne 236 -or [Math]::Abs(($days | Measure-Object netUsd -Sum).Sum - $report.metrics.netUsd) -gt 0.000001) {
            throw "Bilan incohérent pour $title."
        }
        [ordered]@{
            scenario = @{group=$family; name=$title; options=$report.options}
            metrics = $report.metrics
            drawdownLock = $lock
            exits = $exits
            days = $days
        }
    }

    $template = Get-Content docs/study-template.html -Raw
    $data = ConvertTo-Json -InputObject $summaries -Depth 8 -Compress -EscapeHandling EscapeHtml
    $page = $template.Replace('/*DATA*/[]', $data).Replace('Étude ORB 2023','Stratégies 2023')
    $page = $page.Replace('Le coût des sorties ORB','ORB, retour au VWAP et replis en tendance')
    $page = $page.Replace('35 simulations', "$($runs.Count) simulations")
    New-Item -ItemType Directory -Force results | Out-Null
    $json | Set-Content "results/$Name.json" -Encoding utf8NoBOM
    $page | Set-Content "results/$Name.html" -Encoding utf8NoBOM
    Write-Host "$($runs.Count) portefeuilles vérifiés. Rapport dans results/$Name.html"
} finally {
    Pop-Location
}
