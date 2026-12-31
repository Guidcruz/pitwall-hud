<#
.SYNOPSIS
    Roda um projeto de testes (ou um filtro dele) várias vezes seguidas, com a CPU ocupada, para achar teste instável.

.DESCRIPTION
    L.33: o CI do GitHub (2 a 4 núcleos, mais lento que este PC) achou um teste que dependia de relógio e passava sempre
    aqui. Este roteiro imita o runner: -Cpus define o DOTNET_PROCESSOR_COUNT do processo de teste (o pool de threads e o
    xUnit passam a ver só esses núcleos) e -Burn abre trabalhos do PowerShell em laço para ocupar a CPU.

    Não abre o app nem janela nenhuma: só o "dotnet test --no-build" (compile antes). Usa as três variáveis do ambiente
    de teste, com uma pasta de dados temporária nova, apagada no fim, e não fala com a rede.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/qa/test-loop.ps1 -Project tests/PitWall.Settings.Tests -Runs 30 -Cpus 2 -Burn 16
#>
param(
    [Parameter(Mandatory = $true)][string]$Project,
    [string]$Filter = '',
    [int]$Runs = 20,
    [int]$Cpus = 0,
    [int]$Burn = 0,
    [string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$projectPath = if ([System.IO.Path]::IsPathRooted($Project)) { $Project } else { Join-Path $repo $Project }
if (-not (Test-Path $projectPath)) { throw "Projeto não encontrado: $projectPath" }

$data = Join-Path ([System.IO.Path]::GetTempPath()) ('pitwall-testloop-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $data | Out-Null
$env:PITWALL_DATA_DIR = $data
$env:PITWALL_UPDATE_URL = 'http://127.0.0.1:1/releases'
$env:PITWALL_SDK_SUFFIX = '-sim'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
if ($Cpus -gt 0) { $env:DOTNET_PROCESSOR_COUNT = "$Cpus" }

$jobs = @()
$failures = 0
$failedTests = @{}
try {
    for ($i = 0; $i -lt $Burn; $i++) {
        $jobs += Start-Job -ScriptBlock { $x = 0; while ($true) { $x++ } }
    }

    for ($run = 1; $run -le $Runs; $run++) {
        $arguments = @('test', $projectPath, '-c', $Configuration, '--no-build')
        if ($Filter) { $arguments += @('--filter', $Filter) }
        # No PowerShell 5.1, o stderr do dotnet (o xUnit escreve as falhas lá) vira erro: aqui ele só é lido.
        $ErrorActionPreference = 'Continue'
        $output = & dotnet @arguments 2>&1 | ForEach-Object { "$_" }
        $failed = $LASTEXITCODE -ne 0
        $ErrorActionPreference = 'Stop'
        $summary = ($output | Where-Object { $_ -match 'Aprovado!|Com falha!|Passed!|Failed!' }) -join ' '
        if ($failed) {
            $failures++
            foreach ($line in $output) {
                if ($line -match '^\s+(Com falha|Failed) (\S+)') { $failedTests[$Matches[2]] = 1 + [int]$failedTests[$Matches[2]] }
            }
            Write-Output "[$run/$Runs] FALHOU  $summary"
            $output | Where-Object { $_ -match '^\s+(Com falha|Failed) |Exception|Expected' } | Select-Object -First 8 |
                ForEach-Object { Write-Output "    $_" }
        }
        else {
            Write-Output "[$run/$Runs] ok      $summary"
        }
    }
}
finally {
    $jobs | Stop-Job -ErrorAction SilentlyContinue
    $jobs | Remove-Job -Force -ErrorAction SilentlyContinue
    Remove-Item -Recurse -Force $data -ErrorAction SilentlyContinue
}

Write-Output ""
Write-Output "Rodadas: $Runs, com falha: $failures (Cpus=$Cpus, Burn=$Burn, $Configuration)"
foreach ($name in $failedTests.Keys) { Write-Output "  $name : $($failedTests[$name])" }
if ($failures -gt 0) { exit 1 }
