#requires -Version 7.1
param([string]$Plans = 'configs/orb/study2023/strategies-2023.json',
      [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Name = 'families-2023')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../sharedScripts/StudyOutputs.ps1')
Push-Location (Get-QuantForgeRoot)
try {
    Assert-NewStudyFiles @("results/$Name.json", "results/$Name.html", "results/$Name.definition.json")
    dotnet build src/QuantForge.Console -m:1 --configuration Release --verbosity quiet
    if ($LASTEXITCODE) { throw 'Compilation impossible.' }
    $app = 'src/QuantForge.Console/bin/Release/net10.0/QuantForge.Console.dll'
    New-Item -ItemType Directory -Force results | Out-Null
    $path = 'configs/orb/experimentDefinitions/experiment-compare-2023.json'
    if ($PSBoundParameters.ContainsKey('Plans')) {
        $definition = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
        $definition.inputs.plans = $Plans
        $path = "results/$Name.definition.json"
        Write-NewStudyText $path ($definition | ConvertTo-Json -Depth 5)
    }
    $raw = dotnet $app experiment-run $path
    if ($LASTEXITCODE) { throw 'Comparaison interrompue.' }
    $json = $raw -join "`n"
    $runs = $json | ConvertFrom-Json
    Assert-StudyReference $app $runs[0].report.metrics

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

    Publish-AnnualStudy "results/$Name" $json $summaries
    Write-Host "$($runs.Count) portefeuilles vérifiés. Rapport dans results/$Name.html"
} finally {
    Pop-Location
}
