param([string]$Root = "", [Parameter(Mandatory)][string]$Data, [string]$Config = "Release", [int]$RecordAfter = 600)
# Corrida de conferência: abre o PitWall HUD na pasta de teste -Data, liga a gravação pelo painel de diagnóstico,
# fecha o painel (a gravação continua; o Inputs roda sem ele) e minimiza a janela. Depois, race-shots.ps1 tira os
# prints durante a corrida.
# -RecordAfter (decisão do Guilherme de 2026-11-28: a meta da regra 6 vale sem gravação): os primeiros N segundos ficam
# sem "Gravar", para a medição (padrão 600, os 10 min da S1); o roteiro espera com o painel e a janela minimizados e
# só então liga a gravação e fecha o painel. Fica rodando até lá: abrir em segundo plano e o race-shots.ps1 junto
# (com -Data, ele separa o trecho sem gravação). -RecordAfter 0 liga na hora, como antes (o exit-test.ps1).
# Build: Release por padrão, que é o caminho da medição (CPU e memória como o usuário vê; o perf.ps1 também mede em
# Release). A medição em -Config Debug não vale (o Debug servia para a licença de teste, que saiu no GR-020.2).
# Desde a L.37 (decisão 1 da auditoria de 2026-11-27): compila o app no -Config antes de abrir ("RESULTADO: FALHOU
# (build)" se o build falhar, sem abrir nada), diz o commit e a data do PitWallHUD.dll, recusa uma pasta que já tenha um
# ".bad" e, se o app recusar um arquivo ao abrir (um ".bad" novo), fecha o app de teste e termina em "RESULTADO: FALHOU
# (perfil recusado)".
# -Root vazio = a raiz do repositório. Calculada aqui e não no param(): com um [Parameter(...)] o script vira
# avançado, e no PowerShell 5.1 com -File o $PSScriptRoot ainda está vazio quando os padrões do param() rodam.
if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
# Nunca na pasta de dados real (nem dentro dela; regra 9): o app gravaria ali os perfis, o log e a gravação, e o -sim
# fica de fora de propósito. Mesma guarda do perf.ps1 -PrepareOnly, pelo caminho como o PowerShell o entende (um
# relativo vale a partir da pasta atual do PowerShell), normalizado como o Windows ao criar a pasta pelo
# [IO.Path]::GetFullPath (sem o ponto e o espaço do fim: …\PitWallHUD. é a pasta real); o app abre com esse mesmo
# caminho, já resolvido. O que não dá para resolver é recusado: com o PITWALL_DATA_DIR vazio, o app abriria na pasta
# real.
$dataDir = $null
try { $dataDir = [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Data)).TrimEnd('\') } catch { }
if (-not $dataDir) { "recusado: não deu para resolver a pasta -Data ($Data); sem ela o app abriria na pasta de dados real"; return }
$real = @(
  (Join-Path ([Environment]::GetFolderPath("MyDocuments")) "PitWallHUD"),
  (Join-Path $env:USERPROFILE "Documents\PitWallHUD"),
  (Join-Path $env:USERPROFILE "OneDrive\Documentos\PitWallHUD"),
  (Join-Path $env:USERPROFILE "OneDrive\Documents\PitWallHUD")
)
if ($env:OneDrive) { $real += (Join-Path $env:OneDrive "Documentos\PitWallHUD"), (Join-Path $env:OneDrive "Documents\PitWallHUD") }
foreach ($r in $real) {
  $r = [IO.Path]::GetFullPath($r).TrimEnd('\')
  if ($dataDir -ieq $r -or $dataDir.StartsWith($r + '\', [StringComparison]::OrdinalIgnoreCase)) {
    "recusado: $dataDir é a pasta de dados real ($r); a corrida de conferência usa uma pasta de teste (perf.ps1 -PrepareOnly <pasta>)"; return
  }
}
if (Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue) { "Já há um PitWall HUD aberto: feche-o antes"; return }
# Um ".bad" é um arquivo que o app não conseguiu ler: ele segue com o padrão e grava o padrão no lugar (o perfil de
# 27/11 com o binário de 15/11). Os ".bad" da pasta desde $since, como arquivos.
function BadFiles([datetime]$since) {
  @(Get-ChildItem -LiteralPath $dataDir -Recurse -Filter *.bad -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -ge $since })
}
# Diz o que foi recusado, separando o perfil (profiles\) de outro arquivo (o settings.json.bad, por exemplo), como o
# perf.ps1; os dois reprovam. Guarda os motivos em $script:refusedWhy, para o RESULTADO.
function Report-Refused($bad) {
  $profiles = @($bad | Where-Object { $_.Directory.Name -ieq "profiles" } | ForEach-Object { "profiles\$($_.Name)" })
  $others = @($bad | Where-Object { $_.Directory.Name -ine "profiles" } | ForEach-Object { $_.Name })
  $script:refusedWhy = @()
  if ($profiles.Count -gt 0) { "perfil recusado: o app abriu o padrão ($($profiles -join ', '))"; $script:refusedWhy += "perfil recusado" }
  if ($others.Count -gt 0) { "arquivo recusado: $($others -join ', '); o app usou o padrão no lugar dele"; $script:refusedWhy += "arquivo recusado" }
}
# A pasta é guardada entre uma abertura e outra: um ".bad" de antes quer dizer que o perfil "tudo ligado" pode já ter
# virado o padrão. Recusa antes do build, para não gastar CPU com o jogo aberto, e pede uma pasta nova.
$old = @(BadFiles ([datetime]::MinValue))
if ($old.Count -gt 0) {
  "a pasta já tem .bad de uma abertura anterior (o app pode ter gravado o padrão no lugar):"
  Report-Refused $old
  "prepare uma pasta nova (perf.ps1 -PrepareOnly) e abra de novo"
  "RESULTADO: FALHOU ($($script:refusedWhy -join '; '))"; return
}
# Compila o app no -Config antes de abrir (L.37, decisão 1 da auditoria de 2026-11-27): em 27/11 o perf.ps1 mediu um
# Release de 15/11, que recusou o perfil de hoje e abriu o padrão; aqui o risco era o mesmo. Só o build, sem janela;
# com o jogo aberto, rodar antes de entrar no carro (leva uns segundos de CPU).
$build = & dotnet build (Join-Path $Root "src\PitWall.App\PitWall.App.csproj") -c $Config --nologo -v q 2>&1
if ($LASTEXITCODE -ne 0) { $build | Select-Object -Last 20; "build falhou ($Config): abortado, nada foi aberto"; "RESULTADO: FALHOU (build)"; return }
$exe = Join-Path $Root "src\PitWall.App\bin\$Config\net10.0-windows\PitWallHUD.exe"
$dll = Join-Path $Root "src\PitWall.App\bin\$Config\net10.0-windows\PitWallHUD.dll"
if (-not (Test-Path -LiteralPath $exe -PathType Leaf) -or -not (Test-Path -LiteralPath $dll -PathType Leaf)) { "não achei $exe depois do build: abortado"; "RESULTADO: FALHOU (build)"; return }
# O binário que vai abrir: o commit da pasta (e se há mudança não commitada) e a data do PitWallHUD.dll.
$commit = "?"; $dirty = ""
try {
  $commit = (& git -C $Root rev-parse --short HEAD 2>$null | Select-Object -First 1)
  if (& git -C $Root status --porcelain --untracked-files=no 2>$null) { $dirty = " (com mudanças não commitadas)" }
} catch { $commit = "?" }
if (-not $commit) { $commit = "?" }
"binário: commit $commit$dirty · PitWallHUD.dll de $((Get-Item -LiteralPath $dll).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')) · $Config"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
# Só lê qual é a janela da frente; não muda o foco.
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class RaceLaunchQa { [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); }
"@
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
function Cond($prop, $value) { New-Object System.Windows.Automation.PropertyCondition($prop, $value) }
$env:PITWALL_DATA_DIR = $dataDir
$env:PITWALL_UPDATE_URL = "http://127.0.0.1:1/releases"   # porta morta: a procura de atualização não vai ao repositório público
$env:PITWALL_MEMLOG = "30"                                 # memória e alocação no log a cada 30 s
$started = (Get-Date).AddSeconds(-2)
$app = Start-Process $exe -ArgumentList "--debug" -PassThru
Remove-Item Env:\PITWALL_DATA_DIR, Env:\PITWALL_UPDATE_URL, Env:\PITWALL_MEMLOG
"PitWall HUD aberto (pid $($app.Id)) com dados em $dataDir"
$main = $null; $dbg = $null; $rec = $null
for ($i = 0; $i -lt 40 -and -not $rec; $i++) {
  Start-Sleep -Milliseconds 500
  $tops = @($AE::RootElement.FindAll($TS::Children, (Cond $AE::ProcessIdProperty $app.Id)))
  $main = $tops | Where-Object { $_.Current.Name -eq "PitWall HUD" } | Select-Object -First 1
  if (-not $main) { continue }
  $cands = @($main.FindAll($TS::Children, (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::Window)))) +
           @($tops | Where-Object { $_.Current.Name -ne "PitWall HUD" })
  foreach ($c in $cands) {
    foreach ($b in $c.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::Button)))) {
      if ($b.Current.Name -eq "Gravar" -or $b.FindFirst($TS::Descendants, (Cond $AE::NameProperty "Gravar"))) { $rec = $b; $dbg = $c; break }
    }
    if ($rec) { break }
  }
}
# A janela principal já abriu: as configurações e o perfil já foram lidos. Um ".bad" novo é um arquivo recusado, e a
# corrida mediria o padrão (com o perfil, só o Standings): fecha o app de teste e para.
$refused = @(BadFiles $started)
if ($refused.Count -gt 0) {
  Report-Refused $refused
  "o motivo está no [WRN] do log em $dataDir\logs"
  if (-not $app.HasExited) { $app.Kill() }
  "o app de teste foi fechado: prepare uma pasta nova (perf.ps1 -PrepareOnly) e abra de novo"
  "RESULTADO: FALHOU ($($script:refusedWhy -join '; '))"; return
}
if (-not $rec) { "não achei o botão Gravar"; return }
$minimized = [System.Windows.Automation.WindowVisualState]::Minimized
if ($RecordAfter -gt 0) {
  # Decisão do Guilherme de 2026-11-28: a meta da regra 6 vale sem gravação, então os primeiros $RecordAfter s ficam
  # sem "Gravar". O painel não pode fechar (só o Ctrl+Shift+D, no teclado e com a janela do app em foco, o abriria de
  # novo): fica minimizado, e minimizado ele não atualiza nada (TelemetryDebugViewModel.Paused). Tudo pelo UI
  # Automation, sem mouse, sem teclado e sem tirar o foco do jogo.
  $dbg.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState($minimized)
  Start-Sleep -Milliseconds 300
  $main.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState($minimized)
  $at = (Get-Date).AddSeconds($RecordAfter)
  "painel de diagnóstico e janela principal minimizados; sem gravação até $($at.ToString('HH:mm:ss')) ($RecordAfter s: o trecho da meta)"
  while ((Get-Date) -lt $at) {
    Start-Sleep -Seconds 5
    $app.Refresh()
    if ($app.HasExited) { "o app fechou antes de ligar a gravação"; return }
  }
}
# A janela da frente antes de apertar Gravar e depois de fechar o painel: tem de ser a mesma (o jogo, na corrida).
$focusBefore = [RaceLaunchQa]::GetForegroundWindow()
try { $rec.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
catch { "não deu para apertar Gravar ($($_.Exception.Message)): ligue à mão (Ctrl+Shift+D › Gravar)"; return }
Start-Sleep -Seconds 1
$file = Get-ChildItem (Join-Path $dataDir "recordings") -Filter *.pwrec -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($file) { "gravação ligada às $(Get-Date -Format HH:mm:ss): $($file.Name)" } else { "gravação: arquivo não apareceu" }
# Fechar o painel não pode derrubar o roteiro: a gravação já está ligada e continua com o painel aberto.
try {
  $dbg.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
  Start-Sleep -Milliseconds 500
  "painel de diagnóstico fechado (a gravação continua)"
}
catch { "aviso: não deu para fechar o painel de diagnóstico ($($_.Exception.Message)); a gravação continua, e o painel fica minimizado" }
$focusAfter = [RaceLaunchQa]::GetForegroundWindow()
if ($focusAfter -eq $focusBefore) { "foco: o mesmo antes e depois de ligar a gravação (janela $focusBefore)" }
else { "aviso: o foco mudou ao ligar a gravação (de $focusBefore para $focusAfter)" }
if ($RecordAfter -le 0) {
  $main.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState($minimized)
  "janela principal minimizada"
}
