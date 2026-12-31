param(
  [string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
  [int]$Seconds = 180,
  [int]$Every = 30,
  [string]$Config = "Release",
  # Carros no simulador (12 = os de sempre; mais carros clonam os 12 com outros nomes e números).
  [int]$Drivers = 12,
  # "default" = perfil de quem acabou de instalar (só o Standings); "all" = 9 overlays com todas as colunas e opções.
  [string]$Profile = "all",
  # Com -Profile all: quais overlays ficam ligados (para achar qual pesa). Padrão: os 9.
  [string[]]$Overlays = @("standings","relative","inputs","fuel","session","delta","radar","map","sectors"),
  # Com -Profile all: Inputs separado ("separate": true no perfil), em três janelas (gráfico, pedais e volante) em vez
  # de uma. Precisa do "inputs" em -Overlays; com todos os itens ligados, as três partes aparecem.
  [switch]$InputsSplit,
  # Liga a gravação (.pwrec) pelo painel de diagnóstico, como na corrida de conferência.
  [switch]$Record,
  # Mostra a janela principal em vez de deixar o app na bandeja.
  [switch]$Window,
  [string]$SimSpeed = "1",
  # O simulador reenvia o SessionInfo a cada N segundos, como o jogo (~5 s), com resultados, câmeras e acerto que o
  # app não lê (SdkSimulator --yaml-every). 0 = uma vez só, como antes.
  [double]$YamlEvery = 0,
  # Taxa das tabelas (Configurações › Desempenho): 5, 10 ou 20 Hz.
  [int]$TableHz = 10,
  # Com -Profile all: carros por classe no Standings (padrão: todos) e colunas padrão em vez de todas.
  [int]$ClassTop = 2147483647,
  [switch]$DefaultColumns,
  # Só prepara a pasta de dados para a corrida de conferência (race-launch.ps1 -Data <pasta>): não abre o app nem o
  # simulador, não define variáveis de ambiente e não apaga a pasta. Introdução feita e janela principal não minimizada.
  # -Profile all (a S1): settings.json e profiles\Padrão.json "tudo ligado", sons de alerta desligados.
  # -Profile default (a S2, decisões 28 e 29 da auditoria de 2026-11-27): só o settings.json, sem perfil nenhum: o app
  # cria o padrão de fábrica na abertura, com a escala da tela (docs/05 §5.23).
  [string]$PrepareOnly,
  # Com -PrepareOnly: grava mesmo se a pasta já tiver um settings.json ou um profiles\Padrão.json.
  [switch]$Force
)
# Desempenho: o app com o SdkSimulator, medindo CPU e memória privada a cada $Every s; o log do app (PITWALL_MEMLOG=30)
# traz heap, alocação e coletas. Pasta de dados temporária, memória do SDK com sufixo -sim (nunca a do jogo) e servidor
# desligado. Aborta se o iRacing estiver aberto (fora o -PrepareOnly, que só grava a pasta e não abre nada).
# A CPU sai de duas formas: "CPU%" é a % de todos os núcleos (como o Gerenciador de Tarefas: 100 % = a máquina
# inteira) e "1núcleo%" é a % de um núcleo (CPU% × núcleos lógicos: 100 % = um núcleo ocupado o tempo todo). A
# segunda não depende de quantos núcleos o PC tem; é nela que a meta da regra 6 passa a ser fixada (L.2).
# L.37 (decisões 1 e 25 da auditoria de 2026-11-27): em 27/11 este roteiro mediu o Release de 15/11, que recusou em
# silêncio o perfil de hoje (virou ".bad") e abriu o padrão, só com o Standings. Agora ele compila o app e o simulador
# no -Config antes de abrir (falha com "RESULTADO: FALHOU (build)"), diz na primeira linha o commit e a data do
# PitWallHUD.dll medido, conta em cada amostra as janelas de overlay visíveis do app (a amostra abaixo do esperado fica
# marcada e reprova a medição), procura arquivos ".bad" na pasta antes de apagá-la (um perfil recusado reprova) e termina
# com PASSOU ou FALHOU contra a regra 6: CPU média abaixo de 10 % de um núcleo e conjunto de trabalho privado médio
# abaixo de 80 MB (docs/01 §Desempenho; a máxima aparece junto, só como informação). Com mais de 32 carros não há meta
# (o pior caso, só registrado). A última linha é "RESULTADO: PASSOU" ou "RESULTADO: FALHOU (<motivos>)".
# A medição da L.35 (decisão 26): tools/qa/README.md › Medição de desempenho.
# A versão atual do perfil (Profile.CurrentSchemaVersion; o OverlayPacksTests confere): numa versão antiga, a migração
# mudaria os padrões de fábrica (a v4 liga a conta do Combustível).
$profileSchema = 5
# A S2 (-PrepareOnly -Profile default): o perfil nasce no app, de fábrica. Fora dela, o perfil é gravado como sempre.
$factory = $PrepareOnly -and $Profile -eq "default"
if ($PrepareOnly) {
  # Só grava arquivos: pode rodar com o jogo aberto. Nunca na pasta de dados real (nem dentro dela). O caminho como o
  # PowerShell o entende, normalizado como o Windows ao criar a pasta pelo [IO.Path]::GetFullPath (sem o ponto e o
  # espaço do fim: …\PitWallHUD. é a pasta real); o que não dá para resolver é recusado.
  $data = $null
  try { $data = [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PrepareOnly)).TrimEnd('\') } catch { }
  if (-not $data) { "recusado: não deu para resolver a pasta -PrepareOnly ($PrepareOnly)"; return }
  $real = @(
    (Join-Path ([Environment]::GetFolderPath("MyDocuments")) "PitWallHUD"),
    (Join-Path $env:USERPROFILE "Documents\PitWallHUD"),
    (Join-Path $env:USERPROFILE "OneDrive\Documentos\PitWallHUD"),
    (Join-Path $env:USERPROFILE "OneDrive\Documents\PitWallHUD")
  )
  if ($env:OneDrive) { $real += (Join-Path $env:OneDrive "Documentos\PitWallHUD"), (Join-Path $env:OneDrive "Documents\PitWallHUD") }
  foreach ($r in $real) {
    $r = [IO.Path]::GetFullPath($r).TrimEnd('\')
    if ($data -ieq $r -or $data.StartsWith($r + '\', [StringComparison]::OrdinalIgnoreCase)) {
      "recusado: $data é a pasta de dados real ($r); use uma pasta de teste"; return
    }
  }
  if ($Profile -ne "all" -and $Profile -ne "default") { "recusado: -Profile $Profile; com -PrepareOnly vale all (a S1) ou default (a S2)"; return }
  # O padrão de fábrica só nasce sem arquivo de perfil, e este roteiro não apaga nada: nem com -Force.
  $profileFiles = @(Get-ChildItem -LiteralPath (Join-Path $data "profiles") -Filter *.json -File -ErrorAction SilentlyContinue)
  if ($factory -and $profileFiles.Count -gt 0) {
    "recusado: $data já tem perfil (profiles\$($profileFiles[0].Name)); o padrão de fábrica só nasce numa pasta sem perfil: use uma pasta nova"; return
  }
  $mine = @("settings.json", "profiles\Padrão.json")
  $existing = $mine | Where-Object { Test-Path -LiteralPath (Join-Path $data $_) }
  if ($existing -and -not $Force) { "recusado: $data já tem $($existing -join ' e '); use outra pasta ou -Force"; return }
}
else {
  if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
  if (Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue) { "PitWall HUD já aberto: feche-o antes"; return }
  if (Get-Process -Name "SdkSimulator" -ErrorAction SilentlyContinue) { "SdkSimulator já aberto: feche-o antes"; return }
  # Compila o que vai ser medido, no -Config, antes de abrir (decisão 1 da auditoria de 2026-11-27), sem nada na tela.
  foreach ($project in @("src\PitWall.App\PitWall.App.csproj", "tools\SdkSimulator\SdkSimulator.csproj")) {
    $build = & dotnet build (Join-Path $Root $project) -c $Config --nologo -v q 2>&1
    if ($LASTEXITCODE -ne 0) { $build | Select-Object -Last 20; "build falhou ($project, $Config): abortado"; "RESULTADO: FALHOU (build)"; return }
  }
  # O binário medido: o commit da pasta (e se há mudança não commitada) e a data do PitWallHUD.dll que vai abrir.
  $dll = Join-Path $Root "src\PitWall.App\bin\$Config\net10.0-windows\PitWallHUD.dll"
  $commit = "?"; $dirty = ""
  try {
    $commit = (& git -C $Root rev-parse --short HEAD 2>$null | Select-Object -First 1)
    if (& git -C $Root status --porcelain --untracked-files=no 2>$null) { $dirty = " (com mudanças não commitadas)" }
  } catch { $commit = "?" }
  if (-not $commit) { $commit = "?" }
  if (-not (Test-Path -LiteralPath $dll -PathType Leaf)) { "não achei $dll depois do build: abortado"; "RESULTADO: FALHOU (build)"; return }
  "binário: commit $commit$dirty · PitWallHUD.dll de $((Get-Item -LiteralPath $dll).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')) · $Config"
  $data = Join-Path $env:TEMP ("pitwall-perf-" + [Guid]::NewGuid().ToString("N"))
}
New-Item -ItemType Directory -Force $(if ($factory) { $data } else { Join-Path $data "profiles" }) | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
# Na corrida de conferência a janela principal abre normal: o race-launch.ps1 liga a gravação e minimiza ele mesmo.
# (O startMinimized só vale com --autostart; o race-launch.ps1 abre com --debug.)
$min = if ($Window -or $PrepareOnly) { "false" } else { "true" }
[IO.File]::WriteAllText((Join-Path $data "settings.json"), "{ ""schemaVersion"": 2, ""onboardingDone"": true, ""startup"": { ""startMinimized"": $min, ""closeToTray"": true }, ""updates"": { ""auto"": false }, ""performance"": { ""tableRefreshHz"": $TableHz, ""gpuAcceleration"": false, ""lowCpu"": false } }", $utf8)
if ($Profile -eq "all") {
  $cols = if ($DefaultColumns) { '{ }' } else { '{ "status": true, "overall": true, "gained": true, "number": true, "flag": true, "car": true, "iRating": true, "iRatingDelta": true, "license": true, "pit": true, "tire": true, "stint": true, "last": true, "best": true, "gap": true, "interval": true, "trend": true }' }
  $info = (@("track","stype","time","laps","lap","ttemp","atemp","wet","tod","sof","inc","myir","pitproj","wind") | ForEach-Object { """{ ""key"": ""$_"", ""position"": ""Top"" }" -replace '^"', '' }) -join ", "
  $separate = if ($InputsSplit) { "true" } else { "false" }
  if ($InputsSplit -and $Overlays -notcontains "inputs") { "aviso: -InputsSplit sem o inputs em -Overlays não muda nada" }
  $ov = (@("standings","relative","inputs","fuel","session","delta","radar","map","sectors") | ForEach-Object { $on = if ($Overlays -contains $_) { "true" } else { "false" }; """$_"": { ""enabled"": $on, ""showIn"": ""Practice, Qualify, Race"", ""scale"": 1.0, ""opacityOverride"": null, ""placement"": null }" }) -join ", "
  # Corrida de conferência: sons de alerta (Combustível e Radar) desligados de forma explícita, mesmo que o padrão
  # mude. O Mapa fica sem view/shape/aheadMeters/sideBorder/background: cai nos padrões (próximas curvas, redonda,
  # 400 m, borda ligada, com fundo).
  # A conta da parada do Combustível ("Mostrar a conta", desligada no padrão desde a L.17) fica ligada de forma explícita.
  $sounds = if ($PrepareOnly) { """fuel"": { ""sound"": false, ""items"": { ""pitMath"": true } }, ""radar"": { ""sound"": false, ""appear"": ""Always"" }, " } else { """fuel"": { ""items"": { ""pitMath"": true } }, ""radar"": { ""appear"": ""Always"" }, " }
  $profileJson = "{ ""schemaVersion"": $profileSchema, ""name"": ""Padrão"", ""overlays"": { $ov }, $sounds" +
    """standings"": { ""myClassTop"": $ClassTop, ""otherClassesTop"": $ClassTop, ""around"": 4, ""name"": ""Full"", ""car"": ""LogoModel"", ""iRating"": ""Full"", ""stint"": ""Both"", ""ratingGrouping"": ""Separate"", ""columns"": $cols, ""info"": [ $info ] }, " +
    """relative"": { ""ahead"": 4, ""behind"": 4, ""gapDecimals"": 3, ""columns"": { ""position"": true, ""number"": true, ""rating"": true, ""trend"": true, ""gap"": true }, ""info"": [ $info ] }, " +
    """inputs"": { ""separate"": $separate, ""items"": { ""throttle"": true, ""brake"": true, ""clutch"": true, ""steering"": true, ""trace"": true, ""gear"": true, ""speed"": true, ""abs"": true } }, " +
    """session"": { ""items"": { ""track"": true, ""sessionType"": true, ""timeRemaining"": true, ""lapsRemaining"": true, ""temperatures"": true, ""trend"": true, ""wind"": true, ""wetness"": true, ""humidity"": true, ""sof"": true, ""timeOfDay"": true } }, " +
    """map"": { ""items"": { ""highlightMe"": true, ""classColors"": true, ""numbers"": true, ""pitLane"": true, ""finishLine"": true, ""sectors"": true } } }"
} else {
  $profileJson = "{ ""schemaVersion"": $profileSchema, ""name"": ""Padrão"" }"
}
# A S2 não grava perfil: o app o cria ao abrir (SettingsService: sem profiles\Padrão.json, Profile.CreateDefault com a
# escala da tela dos overlays, e o grava). O padrão de fábrica liga só o Standings (os pacotes são da introdução, que
# fica marcada como feita) e deixa o "Aviso sonoro" do Combustível e do Radar desligado: os dois são do perfil, não do
# settings.json.
if (-not $factory) { [IO.File]::WriteAllText((Join-Path $data "profiles\Padrão.json"), $profileJson, $utf8) }
if ($PrepareOnly) {
  "pasta preparada: $data"
  if ($factory) {
    "perfil: nenhum; o app cria o padrão de fábrica na abertura, na escala da tela dos overlays (só o Standings ligado)"
    "sons: o padrão de fábrica nasce com o ""Aviso sonoro"" desligado; na S2, ligue-o no Combustível e no Radar, na janela do app"
  }
  return
}
# As janelas de overlay visíveis do app: as de primeiro nível do processo, visíveis e com os quatro estilos de um overlay
# fora do modo edição (WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE, como no OverlayWindow);
# a janela principal e o painel de diagnóstico não contam.
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class PerfQa {
 delegate bool EnumProc(IntPtr h, IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr h, int index);
 const int OverlayStyles = 0x20 | 0x80 | 0x80000 | 0x8000000;
 public static int VisibleOverlays(int processId) {
  int count = 0;
  EnumWindows((h, l) => {
   uint pid; GetWindowThreadProcessId(h, out pid);
   if (pid == (uint)processId && IsWindowVisible(h) && (GetWindowLong(h, -20) & OverlayStyles) == OverlayStyles) count++;
   return true; }, IntPtr.Zero);
  return count; } }
"@
# Quantas devem estar visíveis: os 9 (ou os de -Overlays), com o Inputs separado em 3 partes no lugar de 1; no padrão,
# só o Standings. Com "Mostrar em" nas três sessões e o Radar em "Aparecer: sempre", todos aparecem na corrida.
$allIds = @("standings","relative","inputs","fuel","session","delta","radar","map","sectors")
$expected = if ($Profile -eq "all") { @($allIds | Where-Object { $Overlays -contains $_ }).Count + $(if ($InputsSplit -and $Overlays -contains "inputs") { 2 } else { 0 }) } else { 1 }
$failures = New-Object System.Collections.Generic.List[string]
$env:PITWALL_SDK_SUFFIX = "-sim"; $env:PITWALL_DATA_DIR = $data; $env:PITWALL_MEMLOG = "30"; $env:PITWALL_UPDATE_URL = "http://127.0.0.1:1/releases"
$simArgs = "$($Seconds + 90) $SimSpeed 85 --drivers $Drivers"
if ($YamlEvery -gt 0) { $simArgs += " --yaml-every " + $YamlEvery.ToString([Globalization.CultureInfo]::InvariantCulture) }
$sim = Start-Process (Join-Path $Root "tools\SdkSimulator\bin\$Config\net10.0-windows\SdkSimulator.exe") -ArgumentList $simArgs -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 2
# Com -Record a janela principal precisa existir para o painel de diagnóstico abrir: sem --autostart (minimiza depois).
$appArgs = if ($Record) { "--debug" } else { "--autostart" }
$app = Start-Process (Join-Path $Root "src\PitWall.App\bin\$Config\net10.0-windows\PitWallHUD.exe") -ArgumentList $appArgs -PassThru
Remove-Item Env:\PITWALL_SDK_SUFFIX, Env:\PITWALL_DATA_DIR, Env:\PITWALL_MEMLOG, Env:\PITWALL_UPDATE_URL
try {
  if ($Record) {
    # "Gravar" no painel de diagnóstico, depois fecha o painel (a gravação continua).
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
    $rec = $null; $dbg = $null
    for ($i = 0; $i -lt 40 -and -not $rec; $i++) {
      Start-Sleep -Milliseconds 500
      $tops = @($AE::RootElement.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $app.Id))))
      $main = $tops | Where-Object { $_.Current.Name -eq "PitWall HUD" } | Select-Object -First 1
      if (-not $main) { continue }
      $cands = @($main.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)))) + @($tops | Where-Object { $_.Current.Name -ne "PitWall HUD" })
      foreach ($c in $cands) {
        foreach ($b in $c.FindAll($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)))) {
          if ($b.Current.Name -eq "Gravar" -or $b.FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, "Gravar")))) { $rec = $b; $dbg = $c; break }
        }
        if ($rec) { break }
      }
    }
    if ($rec) {
      $rec.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 500
      $dbg.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close(); Start-Sleep -Milliseconds 300
      $main.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState([System.Windows.Automation.WindowVisualState]::Minimized)
      "gravação ligada, painel fechado, janela minimizada"
    }
    else { "não achei o botão Gravar"; $failures.Add("gravação não ligada") }
  }
  Start-Sleep -Seconds 20
  $cores = [Environment]::ProcessorCount
  "núcleos: $cores · config: $Config · carros: $Drivers · perfil: $Profile · overlays: $($Overlays -join ',') · inputs separado: $InputsSplit · tabelas: $TableHz Hz · linhas/classe: $ClassTop · colunas padrão: $DefaultColumns · gravação: $Record · janela: $Window"
  $p = Get-Process -Id $app.Id
  $lastCpu = $p.TotalProcessorTime; $lastT = Get-Date
  $rows = @()
  "overlays visíveis esperados: $expected (a amostra com menos fica marcada com <<)"
  "t(s)  CPU%   1núcleo%  WS(MB)  Private(MB)  PrivWS(MB)  threads  handles  overlays"
  $short = 0
  for ($i = 1; $i -le ($Seconds / $Every); $i++) {
    Start-Sleep -Seconds $Every
    $p = Get-Process -Id $app.Id -ErrorAction SilentlyContinue; $now = Get-Date
    if (-not $p -or $p.HasExited) { "o app fechou"; $failures.Add("o app fechou no meio"); break }
    $shown = [PerfQa]::VisibleOverlays($app.Id)
    if ($shown -lt $expected) { $short++ }
    $cpu = ($p.TotalProcessorTime - $lastCpu).TotalSeconds / ($now - $lastT).TotalSeconds / $cores * 100
    $lastCpu = $p.TotalProcessorTime; $lastT = $now
    $pws = (Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Filter "IDProcess=$($app.Id)").WorkingSetPrivate / 1MB
    $core = $cpu * $cores
    $rows += [pscustomobject]@{ t = $i * $Every; cpu = $cpu; core = $core; pws = $pws }
    "{0,4}  {1,5:0.00}  {2,8:0.00}  {3,6:0.0}  {4,8:0.0}  {5,9:0.0}  {6,7}  {7,7}  {8,5}/{9}{10}" -f ($i * $Every), $cpu, $core, ($p.WorkingSet64 / 1MB), ($p.PrivateMemorySize64 / 1MB), $pws, $p.Threads.Count, $p.HandleCount, $shown, $expected, $(if ($shown -lt $expected) { " <<" } else { "" })
  }
  if ($short -gt 0) { $failures.Add("overlays: $short amostra(s) com menos de $expected visíveis") }
  if ($rows.Count -gt 0) {
    $c = $rows | Measure-Object cpu -Average -Maximum; $k = $rows | Measure-Object core -Average -Maximum
    $m = $rows | Measure-Object pws -Average -Maximum -Minimum
    "resumo: CPU média {0:0.00}% (máx {1:0.00}%) de todos os núcleos · média {2:0.00}% (máx {3:0.00}%) de um núcleo · memória privada mín {4:0} / média {5:0} / máx {6:0} MB" -f $c.Average, $c.Maximum, $k.Average, $k.Maximum, $m.Minimum, $m.Average, $m.Maximum
    # Regra 6 (docs/01 §Desempenho; decisão 25 da auditoria de 2026-11-27): as duas metas são pela média; a máxima vai
    # junto só como informação. Com mais de 32 carros não há meta (o pior caso, só registrado).
    $cpuOk = $k.Average -lt 10; $memOk = $m.Average -lt 80
    $verdict = "regra 6: CPU média {0:0.00}% de um núcleo (meta < 10 %): {1} · memória privada (conjunto de trabalho privado) média {2:0} MB (meta < 80 MB): {3} · máximas {4:0.00}% e {5:0} MB, só informação" -f $k.Average, $(if ($cpuOk) { "PASSOU" } else { "FALHOU" }), $m.Average, $(if ($memOk) { "PASSOU" } else { "FALHOU" }), $k.Maximum, $m.Maximum
    if ($Drivers -gt 32) { "$verdict · SEM META com $Drivers carros (pior caso, só registrado; não conta no resultado)" }
    # Decisão do Guilherme de 2026-11-28: a meta vale para o app como o usuário o usa, sem gravação (ferramenta de
    # diagnóstico, desligada para o usuário). Com -Record, o custo da gravação fica só registrado.
    elseif ($Record) { "$verdict · SEM META com a gravação (o custo dela, só registrado; não conta no resultado)" }
    else {
      # O que deixa a medição mais leve que a da regra 6 (ou fora do caminho do usuário): o veredito sai, com o aviso.
      # Conta os overlays ligados, e não as janelas (com -InputsSplit e um a menos, a esperada daria 10).
      $lighter = @()
      if ($Profile -ne "all") { $lighter += "perfil $Profile" }
      elseif (@($allIds | Where-Object { $Overlays -contains $_ }).Count -lt 9) { $lighter += "menos de 9 overlays" }
      if ($Drivers -lt 32) { $lighter += "$Drivers carros" }
      if ($Config -ne "Release") { $lighter += "build $Config (a medição em Debug não vale)" }
      if ($Profile -eq "all" -and $DefaultColumns) { $lighter += "colunas padrão" }
      if ($Profile -eq "all" -and $ClassTop -lt 2147483647) { $lighter += "$ClassTop linhas por classe" }
      if ($TableHz -lt 10) { $lighter += "tabelas a $TableHz Hz" }
      if ($lighter.Count -gt 0) { $verdict += " · mais leve que a regra 6 (32 carros, os 9 overlays com tudo, Release, tabelas a 10 Hz): $($lighter -join ', '); não prova a meta" }
      $verdict
      if (-not $cpuOk) { $failures.Add("CPU média acima de 10 % de um núcleo") }
      if (-not $memOk) { $failures.Add("memória média acima de 80 MB") }
    }
  }
  else { $failures.Add("nenhuma amostra") }
}
finally {
  if (-not $app.HasExited) { $app.Kill() }
  if (-not $sim.HasExited) { $sim.Kill() }
  Start-Sleep -Milliseconds 800
  "--- log do app (memória, avisos e erros):"
  Get-ChildItem (Join-Path $data "logs") -Filter *.log -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName -Encoding UTF8 | Select-String -Pattern "\[ERR\]|\[FTL\]|\[WRN\]|Mem" | ForEach-Object { $_.Line -replace '^\S+ ', '' } }
  # Antes de apagar a pasta: um arquivo que o app não conseguiu ler vira ".bad" e o app segue com o padrão (o perfil de
  # 27/11, recusado pelo binário de 15/11). A medição não vale: o app mediu outra coisa.
  foreach ($bad in @(Get-ChildItem -LiteralPath $data -Recurse -Filter *.bad -ErrorAction SilentlyContinue)) {
    $inProfiles = $bad.Directory.Name -ieq "profiles"
    $rel = if ($inProfiles) { "profiles\$($bad.Name)" } else { $bad.Name }
    if ($inProfiles) { "perfil recusado: o app abriu o padrão ($rel)"; $failures.Add("perfil recusado: o app abriu o padrão") }
    else { "$rel`: o app não conseguiu ler e usou o padrão"; $failures.Add("$rel recusado") }
  }
  if ($Record) {
    $recs = @(Get-ChildItem (Join-Path $data "recordings") -Filter *.pwrec -ErrorAction SilentlyContinue)
    if ($recs.Count -gt 0) { $recs | ForEach-Object { "gravação: {0} ({1:0.0} MB)" -f $_.Name, ($_.Length / 1MB) } }
    else { "gravação: nenhum .pwrec na pasta"; $failures.Add("sem gravação") }
  }
  Remove-Item -Recurse -Force $data -ErrorAction SilentlyContinue
  if ($failures.Count -eq 0) { "RESULTADO: PASSOU" } else { "RESULTADO: FALHOU ($(@($failures | Select-Object -Unique) -join '; '))" }
}
