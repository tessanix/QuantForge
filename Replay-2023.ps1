#requires -Version 7.1
param([string]$Universe = 'configs/universe-2023.json',
      [string]$Options = 'configs/backtest-2023.json',
      [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Name = 'orb-2023')
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet build src/QuantForge.Console --verbosity quiet
    if ($LASTEXITCODE) { throw 'Compilation impossible.' }
    $app = 'src/QuantForge.Console/bin/Debug/net10.0/QuantForge.Console.dll'
    $selection = Get-Content $Universe -Raw | ConvertFrom-Json
    if ($selection.firstMonth -notin (1..12) -or $selection.lastMonth -notin (1..12)) { throw 'Période invalide.' }
    $inputs = @('configs/orb-v1.json', $Options, $Universe)
    foreach ($month in $selection.firstMonth..$selection.lastMonth) {
        foreach ($ticker in $selection.symbols) {
            if ($ticker -cnotmatch '^[A-Z]+$' -or $month -lt 1 -or $month -gt 12) { throw 'Univers invalide.' }
            $inputs += 'data/2023/{0}-2023{1:00}.json.meta.json' -f $ticker,$month
        }
    }
    function Get-ReplayFingerprint {
        foreach ($path in $inputs) {
            $checksum = (Get-FileHash -LiteralPath $path).Hash
            [ordered]@{ file = (Split-Path $path -Leaf); sha256 = $checksum }
        }
    }
    $before = @(Get-ReplayFingerprint)
    $report = dotnet $app replay-2023 configs/orb-v1.json $Options $Universe data/2023
    if ($LASTEXITCODE) { throw 'Rejeu refusé. Aucun rapport remplacé.' }
    $after = @(Get-ReplayFingerprint)
    if (($before | ConvertTo-Json) -cne ($after | ConvertTo-Json)) { throw 'Entrées modifiées pendant le rejeu.' }
    $parsed = ($report -join "`n") | ConvertFrom-Json
    New-Item -ItemType Directory -Force results | Out-Null
    $report | Set-Content "results/$Name.json" -Encoding utf8NoBOM
    [ordered]@{
        inputs = $before
        reportSha256 = (Get-FileHash "results/$Name.json").Hash
        assemblies = @(Get-ChildItem (Split-Path $app) -Filter 'QuantForge*.dll' | ForEach-Object {
            [ordered]@{ file = $_.Name; sha256 = (Get-FileHash $_.FullName).Hash }
        })
    } | ConvertTo-Json -Depth 5 | Set-Content "results/$Name.manifest.json" -Encoding utf8NoBOM
    $parsed.metrics
} finally {
    Pop-Location
}
