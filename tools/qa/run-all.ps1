param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [string]$Out = (Join-Path $env:TEMP "pitwall-qa"), [string[]]$Only = @(), [string]$Config = "Debug")
# Roda os roteiros que não dependem do jogo, um atrás do outro, cada um com o próprio log em $Out\logs e as fotos em
# $Out\shots. Aborta se o iRacing estiver aberto. Nada pode ficar aberto entre um roteiro e outro.
# Aborta também com um PitWall HUD aberto, dizendo qual (pid e caminho): pode ser o app de verdade, e o fim de cada
# roteiro só fecha o que é da build deste repositório e abriu depois do começo (nunca pelo nome só, como antes).
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
$open = @(Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue)
if ($open.Count -gt 0) {
  $which = ($open | ForEach-Object { "pid $($_.Id), $(if ($_.Path) { $_.Path } else { 'caminho desconhecido' })" }) -join "; "
  "PitWall HUD já aberto ($which): feche-o antes. Abortado"; return
}
$buildRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root).TrimEnd('\') + '\'
$before = @(Get-Process -Name "SdkSimulator", "FakeUpdateServer" -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })
# Fecha o que sobrou de um roteiro: só o processo que não estava aberto no começo e cujo executável fica dentro de
# $Root (a build de teste). O resto fica aberto e vai para a tela, para quem roda decidir.
function Stop-Leftover {
  foreach ($p in @(Get-Process -Name "PitWallHUD", "SdkSimulator", "FakeUpdateServer" -ErrorAction SilentlyContinue)) {
    $exePath = $p.Path
    if ($before -notcontains $p.Id -and $exePath -and $exePath.StartsWith($buildRoot, [StringComparison]::OrdinalIgnoreCase)) {
      Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
      "    fechado: $($p.ProcessName) (pid $($p.Id))"
    }
    else { "    deixado aberto (não é da build de teste ou já estava aberto): $($p.ProcessName) (pid $($p.Id), $(if ($exePath) { $exePath } else { 'caminho desconhecido' }))" }
  }
}
$shots = Join-Path $Out "shots"; $logs = Join-Path $Out "logs"
New-Item -ItemType Directory -Force $shots, $logs | Out-Null
$Q = $PSScriptRoot
$tests = [ordered]@{
  "robustness"      = { & "$Q\robustness.ps1" -Root $Root -Config $Config }
  "startup-failure" = { & "$Q\startup-failure.ps1" -Root $Root -S $shots -Config $Config; & "$Q\startup-failure.ps1" -Root $Root -S $shots -Config $Config -Data "Q:\nao-existe\PitWallHUD" }
  "storage-notices" = { & "$Q\storage-notices.ps1" -Root $Root -S $shots -Config $Config }
  "edit-mode"       = { & "$Q\edit-mode.ps1" -Root $Root -S $shots -Config $Config }
  "inputs-split"    = { & "$Q\inputs-split.ps1" -Root $Root -S $shots -Config $Config }
  "exit"            = { & "$Q\exit-test.ps1" -Root $Root -Config $Config }
  "backup-profiles-updates" = { & "$Q\backup-profiles-updates.ps1" -Root $Root -S $shots }
  "special-cases"   = { & "$Q\special-cases.ps1" -Root $Root -S $shots }
  "app-screens"     = { & "$Q\app-screens.ps1" -Root $Root -S $shots }
  "perf"            = { & "$Q\perf.ps1" -Root $Root -Seconds 120 -Every 30 -Profile all -Drivers 32 -Config Release }
}
foreach ($name in $tests.Keys) {
  if ($Only.Count -gt 0 -and $Only -notcontains $name) { continue }
  $t0 = Get-Date
  "=== $name"
  try { & $tests[$name] *> (Join-Path $logs "$name.log") } catch { "ERRO no script: $($_.Exception.Message)" | Out-File (Join-Path $logs "$name.log") -Append }
  Stop-Leftover
  Start-Sleep -Seconds 1
  $log = Get-Content (Join-Path $logs "$name.log")
  "    {0:0} s · {1} linhas · {2}" -f ((Get-Date) - $t0).TotalSeconds, ($log | Measure-Object -Line).Lines, $(if ($log -match "FALHOU|TRAVOU|ERRO") { "ATENÇÃO" } else { "ok" })
}
"logs em $logs · fotos em $shots"
