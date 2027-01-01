#requires -Version 7.1
param(
    [string]$Report = (Join-Path $PSScriptRoot '../../results/orb-2023.json'),
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot '../sharedScripts/StudyOutputs.ps1')

function Measure-LongTradeCosts([System.Text.Json.JsonElement]$Root) {
    $options = $Root.GetProperty('options')
    $fixed = $options.GetProperty('fixedRoundTripUsd').GetDecimal()
    $bps = $options.GetProperty('roundTripBps').GetDecimal()
    if ($fixed -lt 0 -or $bps -lt 0) { throw 'Coûts négatifs.' }

    $count = 0
    $shares = 0L
    $entryValue = 0d
    $gross = 0d
    $reportedFees = 0d
    $minimaApply = $true
    foreach ($session in $Root.GetProperty('sessions').EnumerateArray()) {
        foreach ($trade in $session.GetProperty('trades').EnumerateArray()) {
            $quantity = $trade.GetProperty('shares').GetInt32()
            $entry = $trade.GetProperty('entryUsd').GetDecimal()
            $exit = $trade.GetProperty('exitUsd').GetDecimal()
            $fee = $trade.GetProperty('feesUsd').GetDecimal()
            if ($quantity -le 0 -or $entry -le 0 -or $exit -le 0) { throw 'Quantité ou cours invalide.' }
            $notional = $entry * $quantity
            $gain = ($exit - $entry) * $quantity
            if ($fee -ne ($fixed + $notional * $bps / 10000d) -or
                ($gain - $fee) -ne $trade.GetProperty('netUsd').GetDecimal()) {
                throw "Coûts ou résultat incohérents pour la transaction $($count + 1)."
            }
            # The minima comparison only applies when neither per-share rates nor caps bind.
            if ($quantity -gt 100 -or [math]::Min($entry, $exit) * $quantity -lt 100d) {
                $minimaApply = $false
            }
            $count++
            $shares += $quantity
            $entryValue += $notional
            $gross += $gain
            $reportedFees += $fee
        }
    }

    $net = $gross - $reportedFees
    $metrics = $Root.GetProperty('metrics')
    if ($count -ne $metrics.GetProperty('tradeCount').GetInt32() -or
        $gross -ne $metrics.GetProperty('grossUsd').GetDecimal() -or
        $reportedFees -ne $metrics.GetProperty('feesUsd').GetDecimal() -or
        $net -ne $metrics.GetProperty('netUsd').GetDecimal() -or
        ($options.GetProperty('initialUsd').GetDecimal() + $net) -ne $Root.GetProperty('finalUsd').GetDecimal()) {
        throw 'Totaux du rapport incohérents.'
    }

    $fixedTotal = $count * $fixed
    $variableTotal = $reportedFees - $fixedTotal
    [pscustomobject][ordered]@{
        tradeCount = $count
        sharesBought = $shares
        entryNotionalUsd = $entryValue
        grossUsd = $gross
        fixedFeesUsd = $fixedTotal
        variableFeesUsd = $variableTotal
        feesUsd = $reportedFees
        netUsd = $net
        averageFeeUsd = if ($count) { $reportedFees / $count }
        averageGrossUsd = if ($count) { $gross / $count }
        averageNetUsd = if ($count) { $net / $count }
        actualFeesBpsOfEntry = if ($count) { $reportedFees * 10000d / $entryValue }
        breakEvenAllInUsdPerTrade = if ($count -and $gross -ge 0) { $gross / $count }
        breakEvenAllInBpsOfEntry = if ($count -and $gross -ge 0) { $gross * 10000d / $entryValue }
        breakEvenFixedUsdAtCurrentBps = if ($count -and $gross -ge $variableTotal) { ($gross - $variableTotal) / $count }
        breakEvenBpsAtCurrentFixed = if ($count -and $gross -ge $fixedTotal) { ($gross - $fixedTotal) * 10000d / $entryValue }
        netWithoutVariableFeesUsd = $gross - $fixedTotal
        netWithoutFixedFeesUsd = $gross - $variableTotal
        netAtTieredMinimaOnlyUsd = if ($count -and $minimaApply -and $shares * 2 -le 300000) { $gross - 0.70d * $count }
        netAtFixedMinimaOnlyUsd = if ($count -and $minimaApply) { $gross - 2d * $count }
    }
}

$source = (Resolve-Path -LiteralPath $Report).Path
$document = [System.Text.Json.JsonDocument]::Parse([IO.File]::ReadAllText($source))
try {
    $summary = Measure-LongTradeCosts $document.RootElement
    if ($OutputPath) {
        $target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
        if ($target -eq $source) { throw 'La sortie doit différer du rapport source.' }
        Assert-NewStudyFiles @($target)
        Write-NewStudyText $target ($summary | ConvertTo-Json)
    }
    $summary
} finally {
    $document.Dispose()
}
