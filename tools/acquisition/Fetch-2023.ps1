#requires -Version 7.1
param(
    [ValidateNotNullOrEmpty()]
    [ValidateSet('AAPL','MSFT','AMZN','GOOGL','META','NVDA','AMD','INTC','CSCO','QCOM')]
    [string[]]$Symbols = @('AAPL','MSFT','AMZN','GOOGL','META','NVDA','AMD','INTC','CSCO','QCOM'),
    [ValidateNotNullOrEmpty()]
    [ValidateRange(1,12)]
    [int[]]$Months = 1..12,
    # Offline peut réparer les paires provisoires du cache annuel. VerifyOnly ne modifie aucun fichier.
    [switch]$Offline,
    [switch]$VerifyOnly
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../sharedScripts/StudyOutputs.ps1')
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

Push-Location (Get-QuantForgeRoot)
$authenticated = $false
$missing = 0
try {
    $directory = Join-Path (Get-QuantForgeRoot) 'data/raw/alpaca/sip/2023'
    if (!$VerifyOnly) { [IO.Directory]::CreateDirectory($directory) | Out-Null }
    $app = 'src/QuantForge.Console/bin/Debug/net10.0/QuantForge.Console.dll'
    foreach ($month in $Months) {
        $date = [datetime]::new(2023, $month, 1)
        $start = Get-MonthBoundary $date
        $end = Get-MonthBoundary $date.AddMonths(1)
        foreach ($ticker in $Symbols) {
            $symbol = $ticker.ToUpperInvariant()
            $name = "$symbol-$($date.ToString('yyyyMM', [cultureinfo]::InvariantCulture)).json"
            $file = Join-Path $directory $name
            $manifest = "$file.meta.json"
            $source = @{
                symbol = $symbol
                start = $start
                endExclusive = $end
                timeframe = '1Min'
                feed = 'sip'
                adjustment = 'raw'
            }

            if ($VerifyOnly) {
                Assert-MonthCache $file $manifest $source
                Write-Host "$name vérifié."
                continue
            }
            # Après une interruption, reprendre les paires déjà présentes sans les écraser.
            if (Test-Path -LiteralPath $file) {
                if (!(Test-Path -LiteralPath $manifest) -and (Test-Path -LiteralPath "$manifest.part")) {
                    Assert-MonthCache $file "$manifest.part" $source
                    [IO.File]::Move("$manifest.part", $manifest)
                }
                Assert-MonthCache $file $manifest $source
                Write-Host "$name vérifié."
                continue
            }
            if (Test-Path -LiteralPath $manifest) { throw "Fichier absent pour $manifest." }

            if ((Test-Path -LiteralPath "$file.part") -or (Test-Path -LiteralPath "$manifest.part")) {
                if (!(Test-Path -LiteralPath "$file.part") -or !(Test-Path -LiteralPath "$manifest.part")) {
                    throw "Paire provisoire incomplète pour $name. Vérifier les fichiers .part."
                }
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
                Write-NewStudyText "$file.part" ($bars -join [Environment]::NewLine)
                $metadata = $source + @{
                    retrievedUtc = [DateTimeOffset]::UtcNow.ToString('O')
                    sha256 = (Get-FileHash -LiteralPath "$file.part").Hash
                }
                Write-NewStudyText "$manifest.part" ($metadata | ConvertTo-Json)
                Start-Sleep -Milliseconds 1000
            }
            Assert-MonthCache "$file.part" "$manifest.part" $source
            [IO.File]::Move("$file.part", $file)
            [IO.File]::Move("$manifest.part", $manifest)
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
