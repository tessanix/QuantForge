#requires -Version 7.1
param([switch]$Offline)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $project = 'src/QuantForge.Console'
    dotnet build $project --verbosity quiet
    if ($LASTEXITCODE) { throw 'Compilation impossible.' }
    $app = "$project/bin/Debug/net10.0/QuantForge.Console.dll"
    $file = 'data/AAPL-202303-sip.json'
    if (!$Offline) {
        if (Test-Path $file) { throw 'Fichier existant. Utiliser -Offline pour le rejouer.' }
        New-Item -ItemType Directory -Force data | Out-Null
        $oldKey = $env:ALPACA_API_KEY
        $oldSecret = $env:ALPACA_API_SECRET
        try {
            $env:ALPACA_API_KEY = Read-Host 'Alpaca Paper Key ID' -MaskInput
            $env:ALPACA_API_SECRET = Read-Host 'Alpaca Paper Secret' -MaskInput
            $bars = dotnet $app fetch-bars AAPL 2023-03-01T05:00:00Z 2023-04-01T04:00:00Z
            if ($LASTEXITCODE -or !$bars -or $bars -eq '[]') { throw 'Téléchargement impossible ou vide.' }
        } finally {
            $env:ALPACA_API_KEY = $oldKey
            $env:ALPACA_API_SECRET = $oldSecret
        }
        $bars | Set-Content $file -Encoding utf8NoBOM
        @{
            retrievedUtc = [DateTimeOffset]::UtcNow.ToString('O')
            sha256 = (Get-FileHash $file).Hash
            symbol = 'AAPL'
            feed = 'sip'
            adjustment = 'raw'
            timeframe = '1Min'
            start = '2023-03-01T05:00:00Z'
            endExclusive = '2023-04-01T04:00:00Z'
        } | ConvertTo-Json | Set-Content "$file.meta.json"
    }
    $meta = Get-Content "$file.meta.json" -Raw | ConvertFrom-Json
    if ($meta.symbol -cne 'AAPL' -or $meta.feed -cne 'sip' -or $meta.adjustment -cne 'raw' -or $meta.timeframe -cne '1Min') { throw 'Source inattendue.' }
    if ($meta.sha256 -ne (Get-FileHash $file).Hash) { throw 'Empreinte des données incorrecte.' }
    $report = dotnet $app replay-march-2023 configs/orb-v1.json configs/backtest-demo.json AAPL $file
    if ($LASTEXITCODE) { throw 'Rejeu refusé.' }
    New-Item -ItemType Directory -Force results | Out-Null
    $report | Set-Content results/AAPL-202303.json
    (($report -join "`n") | ConvertFrom-Json).metrics
} finally {
    Pop-Location
}
