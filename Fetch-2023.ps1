#requires -Version 7.1
param(
    [ValidateNotNullOrEmpty()]
    [ValidateSet('AAPL','MSFT','AMZN','GOOGL','META','NVDA','AMD','INTC','CSCO','QCOM')]
    [string[]]$Symbols = @('AAPL','MSFT','AMZN','GOOGL','META','NVDA','AMD','INTC','CSCO','QCOM'),
    [ValidateNotNullOrEmpty()]
    [ValidateRange(1,12)]
    [int[]]$Months = 1..12,
    [switch]$Offline
)

$ErrorActionPreference = 'Stop'
$zone = [TimeZoneInfo]::FindSystemTimeZoneById('Eastern Standard Time')

function Get-MonthBoundary([datetime]$Date) {
    $utc = [TimeZoneInfo]::ConvertTimeToUtc($Date, $zone)
    $utc.ToString('yyyy-MM-ddTHH:mm:ssZ', [cultureinfo]::InvariantCulture)
}

function Assert-MonthCache([string]$Path, [string]$Manifest, [hashtable]$Expected) {
    $doc = [System.Text.Json.JsonDocument]::Parse((Get-Content -LiteralPath $Manifest -Raw))
    try {
        foreach ($name in $Expected.Keys) {
            if ($doc.RootElement.GetProperty($name).GetString() -cne $Expected[$name]) {
                throw "$Manifest incohérent ($name)."
            }
        }
        if ($doc.RootElement.GetProperty('sha256').GetString() -ne (Get-FileHash -LiteralPath $Path).Hash) {
            throw "Empreinte invalide pour $Path."
        }
    } finally {
        $doc.Dispose()
    }
}

Push-Location $PSScriptRoot
$authenticated = $false
$missing = 0
try {
    $directory = New-Item -ItemType Directory -Force data/2023
    $app = 'src/QuantForge.Console/bin/Debug/net10.0/QuantForge.Console.dll'
    foreach ($month in $Months) {
        $date = [datetime]::new(2023, $month, 1)
        $start = Get-MonthBoundary $date
        $end = Get-MonthBoundary $date.AddMonths(1)
        foreach ($ticker in $Symbols) {
            $symbol = $ticker.ToUpperInvariant()
            $name = "$symbol-$($date.ToString('yyyyMM', [cultureinfo]::InvariantCulture)).json"
            $file = Join-Path $directory.FullName $name
            $manifest = "$file.meta.json"
            $source = @{
                symbol = $symbol
                start = $start
                endExclusive = $end
                timeframe = '1Min'
                feed = 'sip'
                adjustment = 'raw'
            }

            # A stop between the two renames leaves a complete, verifiable pair.
            if (Test-Path -LiteralPath $file) {
                if (!(Test-Path -LiteralPath $manifest) -and (Test-Path -LiteralPath "$manifest.part")) {
                    Assert-MonthCache $file "$manifest.part" $source
                    Move-Item -LiteralPath "$manifest.part" -Destination $manifest
                }
                Assert-MonthCache $file $manifest $source
                Write-Host "$name vérifié."
                continue
            }
            if (Test-Path -LiteralPath $manifest) { throw "Fichier absent pour $manifest." }

            $pilot = 'data/AAPL-202303-sip.json'
            if ($name -eq 'AAPL-202303.json' -and (Test-Path -LiteralPath $pilot)) {
                Copy-Item -LiteralPath $pilot -Destination "$file.part"
                Copy-Item -LiteralPath "$pilot.meta.json" -Destination "$manifest.part"
            } elseif ($Offline) {
                $missing++
                continue
            } else {
                if (!$authenticated) {
                    dotnet build src/QuantForge.Console --verbosity quiet
                    if ($LASTEXITCODE) { throw 'Compilation impossible.' }
                    $oldKey = $env:ALPACA_API_KEY
                    $oldSecret = $env:ALPACA_API_SECRET
                    $authenticated = $true
                    $env:ALPACA_API_KEY = Read-Host 'Alpaca Paper Key ID' -MaskInput
                    $env:ALPACA_API_SECRET = Read-Host 'Alpaca Paper Secret' -MaskInput
                }
                Write-Host "Téléchargement de $name"
                $bars = dotnet $app fetch-bars $symbol $start $end
                if ($LASTEXITCODE -or !$bars -or $bars -eq '[]') {
                    throw "Échec ou réponse vide pour $name. Relancer le script pour reprendre."
                }
                $bars | Set-Content -LiteralPath "$file.part" -Encoding utf8NoBOM
                $metadata = $source + @{
                    retrievedUtc = [DateTimeOffset]::UtcNow.ToString('O')
                    sha256 = (Get-FileHash -LiteralPath "$file.part").Hash
                }
                $metadata | ConvertTo-Json | Set-Content -LiteralPath "$manifest.part" -Encoding utf8NoBOM
                Start-Sleep -Milliseconds 1000
            }
            Assert-MonthCache "$file.part" "$manifest.part" $source
            Move-Item -LiteralPath "$file.part" -Destination $file
            Move-Item -LiteralPath "$manifest.part" -Destination $manifest
            Write-Host "$name enregistré."
        }
    }
    if ($missing) { throw "$missing fichier(s) manquant(s). Relancer sans -Offline." }
} finally {
    if ($authenticated) {
        $env:ALPACA_API_KEY = $oldKey
        $env:ALPACA_API_SECRET = $oldSecret
    }
    Pop-Location
}
