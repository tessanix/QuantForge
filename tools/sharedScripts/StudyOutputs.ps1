#requires -Version 7.1

function Get-QuantForgeRoot {
    [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
}

# Le contrôle préalable évite les calculs inutiles. Le renommage exclusif protège aussi
# d'une destination créée par un autre processus pendant l'étude.
function Assert-NewStudyFiles([string[]]$Paths) {
    foreach ($path in $Paths) {
        if (Test-Path -LiteralPath $path) { throw "Destination déjà occupée : $path" }
    }
}

function Write-NewStudyText([string]$Path, [string]$Content) {
    $target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
    $pending = "$target.partial-$([guid]::NewGuid().ToString('N'))"
    $stream = [IO.File]::Open($pending, 'CreateNew', 'Write', 'None')
    try {
        try {
            $bytes = [Text.Encoding]::UTF8.GetBytes($Content + [Environment]::NewLine)
            $stream.Write($bytes, 0, $bytes.Length)
        } finally { $stream.Dispose() }
        [IO.File]::Move($pending, $target)
    } finally {
        if ([IO.File]::Exists($pending)) { [IO.File]::Delete($pending) }
    }
}

# Le témoin est recalculé par le parcours individuel avec les binaires de l'étude.
function Assert-StudyReference(
    [string]$Assembly,
    [object]$Metrics,
    [string]$Definition = 'configs/orb/experimentDefinitions/experiment-replay-2023.json'
) {
    $raw = dotnet $Assembly experiment-run $Definition
    if ($LASTEXITCODE) { throw 'Rejeu du témoin ORB impossible.' }
    $expected = ($raw -join [Environment]::NewLine | ConvertFrom-Json).metrics
    if ($null -eq $expected.tradeCount -or $null -eq $expected.netUsd -or
        $null -eq $Metrics.tradeCount -or $null -eq $Metrics.netUsd -or
        $Metrics.tradeCount -ne $expected.tradeCount -or
        [decimal]$Metrics.netUsd -ne [decimal]$expected.netUsd) {
        throw 'Divergence avec le témoin ORB individuel de cette exécution.'
    }
}

function Publish-AnnualStudy([string]$BasePath, [string]$Json, [object[]]$Summaries) {
    Assert-NewStudyFiles @("$BasePath.json", "$BasePath.html")
    $template = Get-Content -LiteralPath (Join-Path (Get-QuantForgeRoot) 'docs/study-template.html') -Raw
    if (!$template.Contains('/*DATA*/[]')) { throw 'Gabarit HTML incompatible.' }
    if ($Summaries) {
        $template = $template.Replace('Étude ORB 2023', 'Stratégies 2023')
        $template = $template.Replace('Le coût des sorties ORB', 'ORB, retour au VWAP et replis en tendance')
        $template = $template.Replace('35 simulations', "$($Summaries.Count) simulations")
        $data = ConvertTo-Json -InputObject $Summaries -Depth 8 -Compress -EscapeHandling EscapeHtml
    } else {
        $data = $Json.Replace('<', '\u003c')
    }
    $page = $template.Replace('/*DATA*/[]', $data)
    Write-NewStudyText "$BasePath.json" $Json
    Write-NewStudyText "$BasePath.html" $page
}

# Les redirections texte de PowerShell 7.1 modifient les fins de ligne et donc le SHA-256.
# Le manifeste natif est publié en dernier pour que l'import n'observe qu'une paire complète.
function Publish-StudyReplay([string]$Assembly, [string]$Definition, [string]$BasePath) {
    Assert-NewStudyFiles @("$BasePath.json", "$BasePath.manifest.json")
    $target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($BasePath)
    $pending = "$target.partial-$([guid]::NewGuid().ToString('N'))"
    $info = [Diagnostics.ProcessStartInfo]::new('dotnet')
    $info.WorkingDirectory = $PWD.ProviderPath
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    foreach ($arg in @($Assembly, 'experiment-run', $Definition, '--manifest', "$pending.manifest")) {
        $info.ArgumentList.Add($arg)
    }
    $stream = [IO.File]::Open($pending, 'CreateNew', 'Write', 'None')
    try {
        try {
            $process = [Diagnostics.Process]::Start($info)
            try {
                $process.StandardOutput.BaseStream.CopyTo($stream)
                $process.WaitForExit()
                if ($process.ExitCode) { throw 'Rejeu refusé. Aucun rapport publié.' }
            } finally { $process.Dispose() }
        } finally { $stream.Dispose() }
        $manifest = Get-Content -LiteralPath "$pending.manifest" -Raw | ConvertFrom-Json
        if ($manifest.version -cne 'qf.experiment.v1' -or
            $manifest.reportLength -ne (Get-Item -LiteralPath $pending).Length -or
            $manifest.reportSha256 -ne (Get-FileHash -LiteralPath $pending).Hash) {
            throw 'Sortie du rejeu incompatible avec le manifeste.'
        }
        [IO.File]::Move($pending, "$target.json")
        [IO.File]::Move("$pending.manifest", "$target.manifest.json")
    } finally {
        # Seuls les octets temporaires créés par cette invocation sont retirés.
        if ([IO.File]::Exists($pending)) { [IO.File]::Delete($pending) }
        if ([IO.File]::Exists("$pending.manifest")) { [IO.File]::Delete("$pending.manifest") }
    }
}
