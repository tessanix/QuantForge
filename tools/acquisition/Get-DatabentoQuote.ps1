#requires -Version 7.1
param()
$ErrorActionPreference = 'Stop'
$key = [Environment]::GetEnvironmentVariable('DATABENTO_API_KEY', 'Process')
if ([string]::IsNullOrWhiteSpace($key)) {
    $key = [Environment]::GetEnvironmentVariable('DATABENTO_API_KEY', 'User')
}
if ([string]::IsNullOrWhiteSpace($key)) {
    throw 'Définir DATABENTO_API_KEY comme variable de processus ou utilisateur.'
}

# Métadonnées gratuites. Bornes inclusives/exclusives alignées sur dix minutes.
$query = [ordered]@{
    dataset = 'GLBX.MDP3'
    symbols = 'ESH3'
    schema = 'ohlcv-1m'
    stype_in = 'raw_symbol'
    start = '2023-01-17T23:00:00Z'
    end = '2023-01-20T22:00:00Z'
}
$credential = [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes($key + ':'))
try {
    $cost = Invoke-RestMethod -Method Get -Uri 'https://hist.databento.com/v0/metadata.get_cost' -Headers @{ Authorization = 'Basic ' + $credential } -Body $query
    [pscustomobject]@{
        dataset = $query.dataset
        symbol = $query.symbols
        schema = $query.schema
        startUtc = $query.start
        endExclusiveUtc = $query.end
        estimatedCostUsd = $cost
    } | ConvertTo-Json
} finally {
    Remove-Variable key, credential -ErrorAction SilentlyContinue
}
