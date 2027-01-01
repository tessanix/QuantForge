#requires -Version 7.1
param([string]$Universe = 'configs/orb/study2023/universe-2023.json',
      [string]$Options = 'configs/orb/study2023/backtest-2023.json',
      [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Name = 'orb-2023')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../sharedScripts/StudyOutputs.ps1')
Push-Location (Get-QuantForgeRoot)
try {
    Assert-NewStudyFiles @("results/$Name.json", "results/$Name.manifest.json", "results/$Name.definition.json")
    dotnet build src/QuantForge.Console -m:1 --verbosity quiet
    if ($LASTEXITCODE) { throw 'Compilation impossible.' }
    $app = 'src/QuantForge.Console/bin/Debug/net10.0/QuantForge.Console.dll'
    New-Item -ItemType Directory -Force results | Out-Null
    $path = 'configs/orb/experimentDefinitions/experiment-replay-2023.json'
    if ($PSBoundParameters.ContainsKey('Universe') -or $PSBoundParameters.ContainsKey('Options')) {
        $definition = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
        $definition.inputs.options = $Options
        $definition.inputs.universe = $Universe
        $path = "results/$Name.definition.json"
        Write-NewStudyText $path ($definition | ConvertTo-Json -Depth 5)
    }
    Publish-StudyReplay $app $path "results/$Name"
    (Get-Content -LiteralPath "results/$Name.json" -Raw | ConvertFrom-Json).metrics
} finally {
    Pop-Location
}
