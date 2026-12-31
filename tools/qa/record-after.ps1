param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [int]$RecordAfter = 30)
# L.37 (decisão do Guilherme de 2026-11-28: a meta da regra 6 vale sem gravação): o race-launch.ps1 -RecordAfter e o
# race-shots.ps1 -Data juntos, sem o jogo, em uns 2 min. Prepara uma pasta temporária nova com o perf.ps1 -PrepareOnly
# -InputsSplit (o perfil "tudo ligado" da corrida), abre o SdkSimulator com PITWALL_SDK_SUFFIX=-sim, o race-shots.ps1
# em segundo plano (-Data na mesma pasta, -GameProcess SdkSimulator, uma amostra a cada 5 s) e o race-launch.ps1
# -RecordAfter $RecordAfter -Config Debug com o -sim no ambiente, como o exit-test.ps1 (o race-launch.ps1 define a pasta
# de dados e as atualizações na porta 1). Confere, PASSOU/FALHOU por passo:
#   - o "Gravar" pegou com o painel minimizado e o .pwrec apareceu, criado pelo menos $RecordAfter s depois de o app abrir;
#   - o painel de diagnóstico fechou sem aviso;
#   - a janela da frente foi a mesma antes de apertar "Gravar" e depois de fechar o painel;
#   - o uso.csv tem linhas sem e com gravação, e o race-shots.ps1 deu as médias dos dois trechos.
# Depois fecha o app de teste, o simulador e o race-shots.ps1 e apaga as duas pastas temporárias. Travas: aborta com o
# iRacing, o PitWall HUD, o SdkSimulator ou o FakeUpdateServer abertos; nunca a pasta de dados real (a pasta é nova, em
# %TEMP%, e o race-launch.ps1 recusa a real). Não usa o mouse nem o teclado. O app abre janela: só com o "pode rodar".
# Rodar: powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\record-after.ps1
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; "RESULTADO: FALHOU (pré-checagem)"; return }
foreach ($proc in @("PitWallHUD", "SdkSimulator", "FakeUpdateServer")) {
  if (Get-Process -Name $proc -ErrorAction SilentlyContinue) { "$proc já aberto: feche-o antes"; "RESULTADO: FALHOU (pré-checagem)"; return }
}
if ($RecordAfter -lt 10 -or $RecordAfter -gt 120) { "-RecordAfter de 10 a 120 s"; "RESULTADO: FALHOU (pré-checagem)"; return }
# O app quem compila é o race-launch.ps1; o simulador, este roteiro.
"compilando o simulador (Debug)..."
foreach ($project in @("tools\SdkSimulator\SdkSimulator.csproj")) {
  $build = & dotnet build (Join-Path $Root $project) -c Debug --nologo -v q 2>&1
  if ($LASTEXITCODE -ne 0) { $build | Select-Object -Last 20; "build falhou: abortado"; "RESULTADO: FALHOU (build)"; return }
}
$results = New-Object System.Collections.Generic.List[string]
function Check([string]$what, [bool]$ok, [string]$detail = "") {
  $line = "{0} · {1}{2}" -f $(if ($ok) { "PASSOU" } else { "FALHOU" }), $what, $(if ($detail) { " ($detail)" } else { "" })
  $results.Add($line); $line
}
$id = [Guid]::NewGuid().ToString("N")
$d = Join-Path $env:TEMP ("pitwall-recafter-" + $id)
$outDir = Join-Path $env:TEMP ("pitwall-recafter-shots-" + $id)
New-Item -ItemType Directory -Force $outDir | Out-Null
$shotsLog = Join-Path $outDir "race-shots.out.txt"
$shotsErr = Join-Path $outDir "race-shots.err.txt"
$sim = $null; $shots = $null; $testApp = $null; $launch = @()
# O app de teste é só o do pid que o race-launch.ps1 imprime ("PitWall HUD aberto (pid N)"), e só se o executável dele
# for da build desta pasta: o PitWall HUD de verdade, aberto no meio do teste, nunca é lido nem fechado. Sem ele, nada
# é fechado (o passo reprova).
$buildRoot = [IO.Path]::GetFullPath($Root).TrimEnd('\') + '\'
function Find-TestApp($lines) {
  $line = @($lines | Where-Object { $_ -match 'PitWall HUD aberto \(pid (\d+)\)' } | Select-Object -First 1)
  if ($line.Count -eq 0 -or $line[0] -notmatch 'PitWall HUD aberto \(pid (\d+)\)') { return $null }
  $p = Get-Process -Id ([int]$Matches[1]) -ErrorAction SilentlyContinue
  if ($p -and $p.ProcessName -eq "PitWallHUD" -and $p.Path -and $p.Path.StartsWith($buildRoot, [StringComparison]::OrdinalIgnoreCase)) { return $p }
  return $null
}
try {
  & (Join-Path $PSScriptRoot "perf.ps1") -Root $Root -PrepareOnly $d -InputsSplit | ForEach-Object { "  perf.ps1: $_" }
  if (-not (Test-Path -LiteralPath (Join-Path $d "profiles\Padrão.json"))) { Check "pasta preparada" $false $d; return }
  $env:PITWALL_SDK_SUFFIX = "-sim"
  $sim = Start-Process (Join-Path $Root "tools\SdkSimulator\bin\Debug\net10.0-windows\SdkSimulator.exe") -ArgumentList "300 1 85" -PassThru -WindowStyle Hidden
  # O caminho entre aspas: o Start-Process do PowerShell 5.1 junta os argumentos com espaço e não põe aspas.
  $shots = Start-Process powershell -ArgumentList @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "`"$(Join-Path $PSScriptRoot 'race-shots.ps1')`"",
      "-Out", "`"$outDir`"", "-Data", "`"$d`"", "-GameProcess", "SdkSimulator", "-Interval", "5", "-StatusEvery", "1000", "-MaxMinutes", "6") `
    -PassThru -WindowStyle Hidden -RedirectStandardOutput $shotsLog -RedirectStandardError $shotsErr
  Start-Sleep -Seconds 1
  "race-launch.ps1 -RecordAfter $RecordAfter -Config Debug (compila o app e espera; leva uns $($RecordAfter + 40) s)..."
  $launch = @(& (Join-Path $PSScriptRoot "race-launch.ps1") -Root $Root -Data $d -Config Debug -RecordAfter $RecordAfter 2>&1 | ForEach-Object { "$_" })
  Remove-Item Env:\PITWALL_SDK_SUFFIX -ErrorAction SilentlyContinue
  $launch | ForEach-Object { "  race-launch: $_" }
  $testApp = Find-TestApp $launch
  Check "o race-launch.ps1 abriu o app de teste (pelo pid, da build desta pasta)" ([bool]$testApp) $(if ($testApp) { "pid $($testApp.Id)" } else { "não achado: nada será fechado" })
  Check "o race-launch.ps1 não falhou" (-not ($launch -match "RESULTADO: FALHOU"))
  Check "Gravar pegou com o painel minimizado" ([bool]($launch -match "gravação ligada às"))
  $rec = Get-ChildItem (Join-Path $d "recordings") -Filter *.pwrec -ErrorAction SilentlyContinue | Sort-Object CreationTime | Select-Object -First 1
  $after = if ($rec -and $testApp) { ($rec.CreationTime - $testApp.StartTime).TotalSeconds } else { -1 }
  Check "o .pwrec apareceu depois de $RecordAfter s" ($after -ge $RecordAfter) $(if ($rec) { "$($rec.Name), {0:0} s depois de o app abrir" -f $after } else { "nenhum .pwrec" })
  Check "o painel de diagnóstico fechou sem aviso" ([bool]($launch -match "painel de diagnóstico fechado") -and -not ($launch -match "não deu para fechar o painel"))
  Check "a janela da frente foi a mesma antes e depois" ([bool]($launch -match "foco: o mesmo"))
  # Algumas amostras com a gravação ligada; depois fecha o app, e o race-shots.ps1 termina sozinho com as médias.
  Start-Sleep -Seconds 15
  if ($testApp -and -not $testApp.HasExited) { $testApp.Kill() }
  if ($shots -and -not $shots.WaitForExit(30000)) { "o race-shots.ps1 não terminou em 30 s" }
  # A saída do PowerShell filho vem na página de código do console (OEM), não em UTF-8.
  $shotsOut = @(Get-Content -LiteralPath $shotsLog -Encoding Oem -ErrorAction SilentlyContinue)
  $shotsOut | ForEach-Object { "  race-shots: $_" }
  $rows = @(Get-Content -LiteralPath (Join-Path $outDir "uso.csv") -Encoding UTF8 -ErrorAction SilentlyContinue | Select-Object -Skip 1)
  $without = @($rows | Where-Object { $_ -match ';0$' }).Count; $with = @($rows | Where-Object { $_ -match ';1$' }).Count
  Check "o uso.csv tem linhas sem e com gravação" ($without -gt 0 -and $with -gt 0) "$without sem, $with com"
  Check "as médias dos dois trechos" ([bool]($shotsOut -match "^sem grava.{1,4}o: CPU") -and [bool]($shotsOut -match "^com grava.{1,4}o: CPU"))
}
finally {
  Remove-Item Env:\PITWALL_SDK_SUFFIX -ErrorAction SilentlyContinue
  # Só o que este roteiro abriu: o app de teste (pelo pid do race-launch.ps1), o simulador e o race-shots.ps1. Se o
  # race-launch.ps1 parou no meio, o pid ainda pode estar na saída dele.
  if (-not $testApp) { $testApp = Find-TestApp $launch }
  if ($testApp -and -not $testApp.HasExited) { $testApp.Kill() }
  elseif (-not $testApp) { "app de teste não achado pelo pid: nenhum PitWall HUD foi fechado (confira a tela)" }
  if ($sim -and -not $sim.HasExited) { $sim.Kill() }
  if ($shots -and -not $shots.HasExited) { $shots.Kill() }
  Start-Sleep -Milliseconds 800
  Remove-Item -Recurse -Force $d, $outDir -ErrorAction SilentlyContinue
  $bad = @($results | Where-Object { $_ -like "FALHOU*" }).Count
  "RESULTADO: $(if ($results.Count -gt 0 -and $bad -eq 0) { 'PASSOU' } else { "FALHOU ($bad de $($results.Count))" })"
}
