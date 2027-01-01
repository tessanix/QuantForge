#requires -Version 7.1
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$script = Join-Path $PSScriptRoot '../tools/studies/Measure-Costs.ps1'
$report = [IO.Path]::GetTempFileName()
try {
    function Test-Fixture([decimal]$ExitPrice, [int]$Shares = 1) {
        $count = [int]($Shares -gt 0)
        $fees = $count * 0.70d + 0.04d * $Shares
        $gross = ($ExitPrice - 100d) * $Shares
        $net = $gross - $fees
        $trades = @()
        if ($count) {
            $trades += @{ shares = $Shares; entryUsd = 100; exitUsd = $ExitPrice; feesUsd = $fees; netUsd = $net }
        }
        @{
            options = @{ initialUsd = 2200; fixedRoundTripUsd = 0.70d; roundTripBps = 4 }
            finalUsd = 2200d + $net
            sessions = @(@{ trades = $trades })
            metrics = @{ tradeCount = $count; grossUsd = $gross; feesUsd = $fees; netUsd = $net }
        } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $report
        & $script -Report $report
    }

    $zero = Test-Fixture 100 0
    if ($zero.tradeCount -ne 0 -or $null -ne $zero.averageFeeUsd -or
        $null -ne $zero.breakEvenBpsAtCurrentFixed) { throw 'Échec sans transaction.' }
    $loss = Test-Fixture 99
    if ($null -ne $loss.breakEvenAllInUsdPerTrade -or $loss.netUsd -ne -1.74d) { throw 'Échec perte brute.' }
    $exact = Test-Fixture 100.74d

    if ($exact.netUsd -ne 0 -or $exact.breakEvenFixedUsdAtCurrentBps -ne 0.70d -or
        $exact.breakEvenBpsAtCurrentFixed -ne 4d) { throw 'Échec seuil exact.' }
    $fixed = Test-Fixture 100.70d
    if ($null -eq $fixed.breakEvenBpsAtCurrentFixed -or $fixed.breakEvenBpsAtCurrentFixed -ne 0) {
        throw 'Échec taux maximal nul.'
    }
    $small = Test-Fixture 100.40d
    if ($null -ne $small.breakEvenBpsAtCurrentFixed -or $small.netAtTieredMinimaOnlyUsd -ne -0.30d) {
        throw 'Échec coûts fixes supérieurs au brut.'
    }
    $large = Test-Fixture 101 101
    if ($null -ne $large.netAtTieredMinimaOnlyUsd) { throw 'Échec protection du palier.' }
    $invalid = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $invalid.metrics.netUsd += 1
    $invalid | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $report
    $caught = $false
    try { & $script -Report $report | Out-Null }
    catch { $caught = $_.Exception.Message -like 'Totaux du rapport incohérents*' }
    if (!$caught) { throw 'Échec détection des totaux incohérents.' }
    '7 tests de coûts réussis.'
} finally {
    [IO.File]::Delete($report)
}
