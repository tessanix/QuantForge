#requires -Version 7.1
# Après compilation Debug, depuis la racine. N'utilise que les observations synthétiques du dépôt.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
. (Join-Path $root 'tools/sharedScripts/StudyOutputs.ps1')
$app = Join-Path $root 'src/QuantForge.Console/bin/Debug/net10.0/QuantForge.Console.dll'
if (!(Test-Path -LiteralPath $app)) { throw 'Compiler la solution en Debug avant ce contrôle.' }

function Assert-StudyRefused([scriptblock]$Action, [string]$Message) {
    try { & $Action }
    catch {
        if ($_.Exception.Message -like $Message) { return }
        throw
    }
    throw "Refus attendu pour $Message"
}

$temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$folder = Join-Path $temp "quantforge-outputs-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $folder | Out-Null
Push-Location $root
try {
    $base = Join-Path $folder 'annual'
    Publish-AnnualStudy $base '[{"name":"</script>"}]'
    if ((Get-Content -LiteralPath "$base.html" -Raw).Contains('/*DATA*/[]') -or
        !(Get-Content -LiteralPath "$base.html" -Raw).Contains('\u003c/script>')) {
        throw 'Substitution HTML incorrecte.'
    }
    Assert-StudyRefused { Publish-AnnualStudy $base '[]' } 'Destination déjà occupée*'
    $before = (Get-FileHash -LiteralPath "$base.json").Hash
    try { Write-NewStudyText "$base.json" 'autre' }
    catch [IO.IOException] { }
    if ($before -ne (Get-FileHash -LiteralPath "$base.json").Hash) { throw 'Le fichier a été remplacé.' }

    $replay = Join-Path $folder 'synthetic'
    Publish-StudyReplay $app 'configs/examples/orb/experiment-orb-demo.json' $replay
    $import = dotnet $app campaign-import $folder (Join-Path $folder 'campaign') Synthetic
    if ($LASTEXITCODE -or ($import -join [Environment]::NewLine | ConvertFrom-Json).complete -ne 1) {
        throw 'Le manifeste ne permet pas de réimporter le rapport synthétique.'
    }
    $definition = 'configs/examples/orb/experiment-orb-demo.json'
    $metrics = (Get-Content -LiteralPath "$replay.json" -Raw | ConvertFrom-Json).metrics
    Assert-StudyReference $app $metrics $definition
    $metrics.netUsd += 1
    Assert-StudyRefused { Assert-StudyReference $app $metrics $definition } 'Divergence avec le témoin*'
    $metrics.netUsd -= 1
    $metrics.tradeCount += 1
    Assert-StudyRefused { Assert-StudyReference $app $metrics $definition } 'Divergence avec le témoin*'
    $costs = Join-Path $folder 'costs.json'
    & ./tools/studies/Measure-Costs.ps1 -Report "$replay.json" -OutputPath $costs | Out-Null
    Assert-StudyRefused { & ./tools/studies/Measure-Costs.ps1 -Report "$replay.json" -OutputPath $costs } 'Destination déjà occupée*'

    # Déplacer la racine logique de Fetch dans le bac à sable pour tester sans cache existant.
    New-Item -ItemType Directory -Path (Join-Path $folder 'tools/sharedScripts') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $folder 'tools/acquisition') -Force | Out-Null
    Copy-Item -LiteralPath 'tools/sharedScripts/StudyOutputs.ps1' -Destination (Join-Path $folder 'tools/sharedScripts')
    $fetch = Join-Path $folder 'tools/acquisition/Fetch-2023.ps1'
    Copy-Item -LiteralPath 'tools/acquisition/Fetch-2023.ps1' -Destination $fetch
    $missing = $false
    try { & $fetch -Symbols AAPL -Months 3 -VerifyOnly }
    catch [System.Management.Automation.ItemNotFoundException] { $missing = $true }
    if (!$missing -or (Test-Path -LiteralPath (Join-Path $folder 'data'))) {
        throw 'Vérification seule non respectée.'
    }

    $directory = New-Item -ItemType Directory -Path (Join-Path $folder 'data/raw/alpaca/sip/2023') -Force
    $cache = Join-Path $directory.FullName 'AAPL-202303.json'
    $pilot = Join-Path $folder 'data/AAPL-202303-sip.json'
    Write-NewStudyText $pilot '[{}]'
    $metadata = @{
        symbol = 'AAPL'
        start = '2023-03-01T05:00:00Z'
        endExclusive = '2023-04-01T04:00:00Z'
        timeframe = '1Min'
        feed = 'sip'
        adjustment = 'raw'
        sha256 = (Get-FileHash -LiteralPath $pilot).Hash
    }
    # Même valide, le pilote à la racine ne doit pas servir de source de secours.
    Write-NewStudyText "$pilot.meta.json" ($metadata | ConvertTo-Json)
    Assert-StudyRefused { & $fetch -Symbols AAPL -Months 3 -Offline } '1 fichier(s) manquant(s)*'
    if (Get-ChildItem -LiteralPath $directory.FullName -Force) { throw 'Copie du pilote inattendue.' }
    if ($metadata.sha256 -ne (Get-FileHash -LiteralPath $pilot).Hash) { throw 'Pilote modifié.' }

    Write-NewStudyText "$cache.part" '[{}]'
    Assert-StudyRefused { & $fetch -Symbols AAPL -Months 3 -Offline } 'Paire provisoire incomplète*'
    Write-NewStudyText "$cache.meta.json.part" ($metadata | ConvertTo-Json)
    & $fetch -Symbols AAPL -Months 3 -Offline
    & $fetch -Symbols AAPL -Months 3 -VerifyOnly
    if ($metadata.sha256 -ne (Get-FileHash -LiteralPath $cache).Hash) { throw 'Cache modifié.' }
    'Sorties, manifeste natif et vérification hors ligne validés.'
} finally {
    Pop-Location
    $resolved = (Resolve-Path -LiteralPath $folder).Path
    if ($resolved -eq $folder -and [IO.Path]::GetDirectoryName($resolved) -eq [IO.Path]::TrimEndingDirectorySeparator($temp)) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
