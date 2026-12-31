param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [string]$Config = "Debug")
# Sair do app com a gravação ligada: o processo tem de terminar sozinho (em 2026-10-09 ficava pendurado procurando
# o jogo). Usa o simulador e uma pasta de dados temporária; race-launch.ps1 liga a gravação.
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
if (Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue) { "PitWall HUD já aberto: feche-o antes"; return }
# Compila o simulador no -Config antes de abrir (L.37, decisão 1 da auditoria de 2026-11-27); o app, quem compila é o
# race-launch.ps1.
"compilando o simulador ($Config)..."
foreach ($project in @("tools\SdkSimulator\SdkSimulator.csproj")) {
  $build = & dotnet build (Join-Path $Root $project) -c $Config --nologo -v q 2>&1
  if ($LASTEXITCODE -ne 0) { $build | Select-Object -Last 20; "build falhou: abortado"; "RESULTADO: FALHOU (build)"; return }
}
$d = Join-Path $env:TEMP ("pitwall-exit-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $d | Out-Null
[IO.File]::WriteAllText((Join-Path $d "settings.json"), '{ "schemaVersion": 2, "onboardingDone": true, "startup": { "closeToTray": false } }', (New-Object System.Text.UTF8Encoding($false)))
# Só o -sim aqui (o race-launch.ps1 não o define: na corrida de conferência ele lê o jogo); a pasta de dados e as
# atualizações na porta 1 (PITWALL_DATA_DIR e PITWALL_UPDATE_URL) quem define é o race-launch.ps1.
$env:PITWALL_SDK_SUFFIX = "-sim"
$sim = Start-Process (Join-Path $Root "tools\SdkSimulator\bin\$Config\net10.0-windows\SdkSimulator.exe") -ArgumentList "120 1 85" -PassThru -WindowStyle Hidden
Start-Sleep -Milliseconds 500
# -RecordAfter 0: a gravação ligada na hora (o padrão do race-launch.ps1 espera 10 min, para a medição sem gravação).
& (Join-Path $PSScriptRoot "race-launch.ps1") -Root $Root -Data $d -Config $Config -RecordAfter 0
Remove-Item Env:\PITWALL_SDK_SUFFIX
try {
  Start-Sleep -Seconds 5
  $p = Get-Process -Name PitWallHUD -ErrorAction SilentlyContinue | Select-Object -First 1
  # O race-launch.ps1 recusa sem abrir nada (pasta real, build que falta, outro PitWall HUD aberto) e diz por quê
  # nas linhas acima: sem o app, não há o que fechar.
  if (-not $p) { "ERRO: nenhum PitWall HUD aberto: o race-launch.ps1 não o abriu (o motivo está nas linhas acima) ou ele fechou sozinho; nada a conferir"; return }
  $p.CloseMainWindow() | Out-Null
  if ($p.WaitForExit(15000)) { "app saiu sozinho: OK" } else {
    "TRAVOU: não saiu em 15 s"
    $p.Kill()
  }
  Get-Content (Join-Path $d "logs\*.log") -Encoding UTF8 | Select-Object -Last 6 | ForEach-Object { $_ -replace '^\S+ ', '' }
}
finally {
  if (-not $sim.HasExited) { $sim.Kill() }
  Start-Sleep -Milliseconds 500
  Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue
}
