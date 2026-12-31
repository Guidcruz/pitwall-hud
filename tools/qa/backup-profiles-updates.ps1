param([string]$Root = "", [string]$S = (Join-Path $env:TEMP "pitwall-qa-shots"), [string]$Case = "all",
  [ValidateSet("Portuguese", "English", "Spanish")][string]$Language = "Portuguese", [ValidateSet("Dark", "Light")][string]$Theme = "Dark")
# Backup, perfis e atualização na tela (L.6, parte 2; docs/03 §1, §4 e §6, docs/11 › Perfis).
# Desde o GR-020 o app é todo gratuito, sem licença: os casos de "grátis" e "apoiador" viraram um só. Um app por caso,
# cada um numa pasta de dados temporária nova, apagada no fim. -Case (padrão all, os 10 casos em sequência; backup,
# profiles ou updates rodam só o grupo):
# EXPERIMENTAIS, fora do all e dos grupos (só com -Case <nome>): os 4 casos de importar. O arrasto OLE por roteiro trava
# neste PC (rodada de 2026-11-15: todo arrasto deu "travou"); importar virou passo manual (tools/qa/README.md, docs/10).
# As travas do arrasto ficam no código.
#   backup-files             não abre o app: só grava numa pasta temporária nova (que fica, para o passo manual) uma
#                            pasta de dados com 4 perfis (data\) e os .pwhud de teste (arquivos\). Diz a pasta no fim.
#   backup-import            4 perfis: arrasta um .pwhud para "Importar"; Mesclar (o "Padrão" do arquivo vira
#                            "Padrão (importado)" e o "Endurance" entra, sem limite de perfis), Substituir tudo (saem
#                            os 6, entram os do arquivo, ativo o do arquivo) e "Restaurar" o backup de antes da primeira
#                            importação em Backups recentes. Confere a prévia, os arquivos de perfil e os backups de
#                            segurança.
#   backup-bad-files         arquivo danificado, zip sem manifest.json, de outro formato e de uma versão mais nova do app:
#                            cada um dá "não é um backup válido", sem prévia e sem mudar nada; um backup ilegível na
#                            pasta de backups não aparece na lista.
#   backup-old-version       um .pwhud da versão 0.0.9 com um perfil do esquema 1 entra e o perfil é migrado (esquema
#                            atual, $profileSchema; taxa das tabelas volta para a padrão).
#   backup-auto              automático diário: grava ao abrir; liga e desliga a chave, troca para "Ao fechar
#                            o app" e, fechando o app pelo X, grava outro.
#   profiles                 pelo menu do seletor de perfil (L.21): com um perfil só o Excluir fica apagado; criar,
#                            renomear (com nome repetido e vazio), duplicar, trocar pela lista do menu, excluir (com
#                            confirmação) e, sem limite, criar o 6º e duplicar o 7º ("Perfis: N" no rodapé).
#   car-switch               com o SdkSimulator: entrar com o carro ativa o perfil dele; trocar à mão pelo menu
#                            não é desfeito; no "Editar perfil…", "+ Carro atual" passa o carro para outro perfil e
#                            "Limpar" tira.
#   update-offline           "Verificar atualizações" com o servidor fora do ar (porta 1): "não deu para procurar agora".
#   update-current           servidor de releases do roteiro com a versão atual e uma mais velha: "você está na versão
#                            mais recente".
#   update-new               servidor com a 99.0.0 e a beta 99.1.0-beta.1: no canal Estável, "versão 99.0.0
#                            disponível"; o botão "Baixar e instalar" aparece e NÃO é clicado.
#   update-beta              canal Beta: "versão 99.1.0-beta.1 disponível"; nada é clicado além do Verificar.
#   update-signed            assinatura do instalador (L.30): o servidor do roteiro serve a 99.0.0 com um instalador
#                            falso (bytes aleatórios), o .sha256 e o .sig assinado com uma chave de TESTE gerada na hora
#                            (InstallerTool installer-keygen numa pasta temporária; a pública vai ao app Debug por
#                            PITWALL_UPDATE_KEY). "Baixar e instalar" é clicado: "versão 99.0.0 pronta para instalar",
#                            o instalador e o .sig na pasta de atualizações; "Instalar agora" aparece e NÃO é clicado.
#   update-unsigned          a mesma release sem o .sig: "Baixar e instalar" dá "a versão 99.0.0 foi recusada", o
#                            botão "Abrir a página de download" (não clicado), nada baixado do instalador e o log
#                            "recusado: Unsigned".
#   update-badsig            o .sig assinado por outra chave de teste: o instalador é baixado e apagado, "foi
#                            recusada", log "recusado: BadSignature"; um "Verificar atualizações" depois não baixa de novo.
# Exportar (a caixa Salvar do Windows) e importar (pela caixa Abrir ou arrastando) são passos manuais
# (tools/qa/README.md): a automação da caixa não funciona neste PC (L.6, parte 1) e o arrasto por roteiro trava. Os casos
# experimentais de importar arrastam o arquivo: um arrasto do Windows (OLE) que começa com o cursor já em cima da área de
# importar e solta sozinho, sem clique; ele MOVE O CURSOR (não mexa no mouse). O arrasto cancela sozinho, sem
# soltar nada, em 6 s ou ao mover o mouse (o cursor real é conferido a cada passo); aí o cursor fica com a pessoa e
# os arrastos seguintes da rodada não são feitos (FALHOU, "o mouse foi mexido num arrasto anterior").
# Travas: aborta com o iRacing, o PitWall HUD ou o SdkSimulator abertos, no começo e antes de cada caso; recusa a pasta
# de dados real em qualquer parâmetro e em todo arquivo arrastado; só o build Debug (o único que aceita a chave de teste
# do instalador); PITWALL_SDK_SUFFIX=-sim (no app e no simulador);
# PITWALL_UPDATE_URL só a porta 1 ou o servidor de releases deste roteiro (127.0.0.1, porta livre), nunca o GitHub,
# conferido no ambiente do app antes do "Verificar atualizações", junto com o servidor vivo e "Atualizar
# automaticamente" desligado no settings.json. Os links de download das releases falsas apontam para a porta 1: nada
# pode ser baixado nem instalado; só nos 3 casos de assinatura eles vão para o servidor do roteiro, que serve o
# instalador falso, e PITWALL_UPDATE_KEY tem de ser a pública da chave de teste do caso. O roteiro nunca clica em
# Exportar, Alterar pasta, Abrir pasta, Mostrar na pasta, na área de importar, em Instalar agora, Ver novidades, Abrir a
# página de download nem liga "Atualizar automaticamente" (lista negra no Press); "Baixar e instalar" só nos 3 casos de
# assinatura, depois de conferir de novo o ambiente, o servidor e o automático desligado. As chaves de teste do
# instalador só têm o CAMINHO passado ao InstallerTool: o roteiro nunca lê os arquivos.
# UI Automation (Invoke, Select, Toggle e Value) e, no arrasto, o cursor; a janela fica por cima das outras.
# Fotos (nenhuma com uma caixa #32770 do app aberta), o que o servidor de releases recebeu e as linhas do log do app vão
# para $S (<caso>-*); no fim, um PASSOU ou FALHOU por passo e o RESULTADO (FALHOU sem nenhum passo).
# Rodar: powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\backup-profiles-updates.ps1 [-Case backup] [-S <pasta das fotos>]
#   [-Language Portuguese|English|Spanish] [-Theme Dark|Light]: o idioma e o tema gravados no settings.json temporário,
#   com os textos lidos do .resx do mesmo idioma (padrão Português e escuro). Conferido nos casos de atualização (tela
#   da L.30, 25/11); os outros casos foram feitos em Português.
# Arquivos do passo manual de importar: ... -File tools\qa\backup-profiles-updates.ps1 -Case backup-files
# A versão atual do perfil (Profile.CurrentSchemaVersion; o OverlayPacksTests confere): numa versão antiga, a migração
# mudaria os padrões de fábrica (a v4 liga a conta do Combustível).
$profileSchema = 5
if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
# Aborto antes de qualquer caso: o motivo e um RESULTADO de FALHOU, para quem lê só o fim do log (run-all).
function PreAbort([string]$why) { $why; "RESULTADO: FALHOU (pré-checagem: $why)" }
$groups = [ordered]@{
  backup   = @("backup-auto")
  profiles = @("profiles", "car-switch")
  updates  = @("update-offline", "update-current", "update-new", "update-beta", "update-signed", "update-unsigned", "update-badsig")
}
# Os casos que baixam o instalador falso do servidor do roteiro (assinatura Ed25519, L.30).
$signatureCases = @("update-signed", "update-unsigned", "update-badsig")
$allCases = @($groups.Values | ForEach-Object { $_ })
# Fora do all: o arrasto OLE por roteiro trava neste PC (2026-11-15); importar é passo manual. Só pelo nome.
$experimental = @("backup-import", "backup-bad-files", "backup-old-version")
# Ferramenta para o passo manual: grava os arquivos de teste e não abre o app.
$fileTools = @("backup-files")
$todo = @(if ($Case -eq "all") { $allCases } elseif ($groups.Contains($Case)) { $groups[$Case] } elseif ($allCases -contains $Case -or $experimental -contains $Case -or $fileTools -contains $Case) { $Case })
if ($todo.Count -eq 0) { PreAbort "caso desconhecido: $Case (use all, $(@($groups.Keys) -join ', ') ou um destes: $(($allCases + $experimental + $fileTools) -join ', '))"; return }
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { PreAbort "iRacing aberto: abortado"; return }
foreach ($proc in @("PitWallHUD", "SdkSimulator")) {
  if (Get-Process -Name $proc -ErrorAction SilentlyContinue) { PreAbort "$proc já aberto: feche-o antes"; return }
}

# --- Travas de pasta e de servidor --------------------------------------------------------------------------------
$realData = @(
  [IO.Path]::Combine([Environment]::GetFolderPath("MyDocuments"), "PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "OneDrive\Documentos\PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "OneDrive\Documents\PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "Documents\PitWallHUD")
) | Where-Object { $_ -and [IO.Path]::IsPathRooted($_) } | ForEach-Object { [IO.Path]::GetFullPath($_).TrimEnd('\') }
# O caminho como o PowerShell o entende: um relativo vale a partir da pasta atual do PowerShell (a do Resolve-Path), e
# não da pasta do processo, que o [IO.Path]::GetFullPath usaria; serve também para um caminho que ainda não existe.
# Num drive que o PowerShell não conhece, um caminho absoluto ainda é resolvido; o resto devolve nulo. Depois, o
# [IO.Path]::GetFullPath normaliza como o Windows ao criar a pasta: tira o ponto e o espaço do fim (…\PitWallHUD. e
# …\PitWallHUD com um espaço no fim são a pasta real).
function FullPath([string]$path) {
  $resolved = $null
  try { $resolved = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($path) }
  catch { try { if ([IO.Path]::IsPathRooted($path)) { $resolved = $path } } catch { } }
  if (-not $resolved) { return $null }
  try { return [IO.Path]::GetFullPath($resolved).TrimEnd('\') } catch { return $null }
}
# Verdadeiro para a pasta de dados real ou algo dentro dela, e para um caminho que não dá para resolver.
function IsRealData([string]$path) {
  if (-not $path) { return $false }
  $full = FullPath $path
  if (-not $full) { return $true }
  $full = $full.TrimEnd('\') + "\"
  foreach ($real in $realData) { if ($full.StartsWith($real + "\", [StringComparison]::OrdinalIgnoreCase)) { return $true } }
  return $false
}
foreach ($given in @($Root, $S, $env:PITWALL_DATA_DIR)) {
  if (IsRealData $given) { PreAbort "pasta de dados real (ou caminho que não dá para resolver): abortado ($given)"; return }
}
$DeadUrl = "http://127.0.0.1:1/"
if ($env:PITWALL_UPDATE_URL -and -not $env:PITWALL_UPDATE_URL.StartsWith("http://127.0.0.1:", [StringComparison]::Ordinal)) { PreAbort "PITWALL_UPDATE_URL fora do permitido neste terminal ($env:PITWALL_UPDATE_URL): abortado"; return }

# Só o build Debug aceita a chave de teste do instalador (InstallerKeys, PITWALL_UPDATE_KEY).
$appExe = Join-Path $Root "src\PitWall.App\bin\Debug\net10.0-windows\PitWallHUD.exe"
$toolExe = Join-Path $Root "tools\InstallerTool\bin\Debug\net10.0\InstallerTool.exe"
$simExe = Join-Path $Root "tools\SdkSimulator\bin\Debug\net10.0-windows\SdkSimulator.exe"
$needsSim = @($todo | Where-Object { $_ -match "^car-switch" }).Count -gt 0
# Os casos de assinatura usam o InstallerTool (chaves de teste e o .sig).
$needsTool = @($todo | Where-Object { $signatureCases -contains $_ }).Count -gt 0
$exes = @($appExe) + $(if ($needsTool) { @($toolExe) } else { @() }) + $(if ($needsSim) { @($simExe) } else { @() })
foreach ($exe in $exes) {
  if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { PreAbort "falta $exe (rode dotnet build PitWallHUD.sln, em Debug): abortado"; return }
}

function PortOpen([int]$port) {
  $client = New-Object Net.Sockets.TcpClient
  try { $client.Connect("127.0.0.1", $port); return $true } catch { return $false } finally { $client.Close() }
}
if (PortOpen 1) { PreAbort "a porta 1 respondeu: o servidor 'fora do ar' não vale: abortado"; return }

$sac = (Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy" -ErrorAction SilentlyContinue).VerifiedAndReputablePolicyState
$sacText = switch ($sac) { 0 { "desligado" } 1 { "LIGADO (DLL recém-compilada pode ser barrada)" } 2 { "avaliação" } default { "desconhecido" } }

# A versão do build (sem o "+commit"), para a release "em dia".
$appVersion = ([Diagnostics.FileVersionInfo]::GetVersionInfo($appExe).ProductVersion -split '\+')[0]
if (-not $appVersion) { $appVersion = "0.1.0" }

# --- Textos da interface, do .resx do idioma do app (-Language; padrão Português, o .resx neutro) ------------------
$resxFile = switch ($Language) { "English" { "Strings.en.resx" } "Spanish" { "Strings.es.resx" } default { "Strings.resx" } }
[xml]$resx = [IO.File]::ReadAllText((Join-Path $Root "src\PitWall.UI\Localization\$resxFile"), [Text.Encoding]::UTF8)
$T = @{}
foreach ($d in $resx.root.data) { $T[[string]$d.name] = [string]$d.value }
$needed = @("App.Name", "Nav.Overlays", "Nav.Backup", "Nav.About", "Game.Connected",
  "Common.Cancel", "Common.Save", "Settings.OpenFolder",
  "Overlays.BackgroundOpacity", "Profiles.SelectorName", "Profiles.Edit", "Profiles.AutoCars",
  "Profiles.New", "Profiles.Rename", "Profiles.Duplicate", "Profiles.Delete",
  "Profiles.ConfirmDelete", "Profiles.NewBaseName", "Profiles.CopySuffix", "Profiles.NameTaken",
  "Profiles.InvalidName", "Profiles.Count", "Profiles.AddCar",
  "Profiles.ClearCars", "Profiles.Cars",
  "Bkp.ExportAll", "Bkp.ExportCurrent", "Bkp.Drop", "Bkp.Merge", "Bkp.Replace", "Bkp.ReplaceDesc", "Bkp.ImportedSuffix",
  "Bkp.FileInfo", "Bkp.Plan.Removed", "Bkp.Plan.Added", "Bkp.Plan.Renamed", "Bkp.Plan.General",
  "Bkp.Plan.Personal", "Bkp.Plan.Active", "Bkp.Apply", "Bkp.Imported", "Bkp.Invalid", "Bkp.Auto",
  "Bkp.OnClose", "Bkp.Daily", "Bkp.ChangeFolder", "Bkp.Recent", "Bkp.NoBackups", "Bkp.Kind.Automatic",
  "Bkp.Note.Daily", "Bkp.Note.BeforeImport", "Bkp.Restore", "Bkp.RestoreAsk", "Bkp.Restored", "Bkp.ShowFile",
  "About.Check", "About.Updates", "About.AutoUpdate", "About.Update.UpToDate", "About.Update.Available",
  "About.Update.CheckFailed", "About.Update.Download", "About.Update.Install", "About.Update.Notes", "About.Update.Ready",
  "About.Update.Rejected", "About.Update.RejectedDetail", "About.Update.DownloadPage")
$missing = @($needed | Where-Object { -not $T.ContainsKey($_) })
if ($missing.Count -gt 0) { PreAbort "textos não encontrados no $resxFile`: $($missing -join ', '): abortado"; return }

New-Item -ItemType Directory -Force $S | Out-Null
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, WindowsBase, UIAutomationClient, UIAutomationTypes, System.IO.Compression
$q65 = @'
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Net;
using System.Net.Sockets; using System.Runtime.InteropServices; using System.Text; using System.Threading;
using System.Windows.Forms;

public static class Q65Win {
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
 public delegate bool EnumProc(IntPtr h, IntPtr l);
 [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
 [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
 [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
 [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
 [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint from, uint to, bool attach);
 [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
 [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
 // Traz a janela para a frente e a ativa, sem mouse nem teclado. O SetForegroundWindow sozinho é recusado pelo Windows
 // quando quem chama não está na frente (o roteiro roda por trás); ligando a fila de entrada desta thread à da janela que
 // está na frente (AttachThreadInput), a troca é permitida. Devolve se a janela ficou na frente.
 public static bool Activate(IntPtr h) {
  if (h == IntPtr.Zero) return false;
  IntPtr fg = GetForegroundWindow();
  if (fg == h) return true;
  uint p;
  uint me = GetCurrentThreadId();
  uint fgThread = fg == IntPtr.Zero ? 0 : GetWindowThreadProcessId(fg, out p);
  uint target = GetWindowThreadProcessId(h, out p);
  bool a1 = fgThread != 0 && fgThread != me && AttachThreadInput(me, fgThread, true);
  bool a2 = target != me && target != fgThread && AttachThreadInput(me, target, true);
  try {
   if (IsIconic(h)) ShowWindow(h, 9); // SW_RESTORE
   BringWindowToTop(h);
   SetForegroundWindow(h);
  }
  finally {
   if (a1) AttachThreadInput(me, fgThread, false);
   if (a2) AttachThreadInput(me, target, false);
  }
  return GetForegroundWindow() == h; }
 // Último recurso do seletor de perfil: um clique em (x, y), só se o ponto é de uma janela do processo pid; o cursor
 // volta para onde estava. Devolve "ok" ou o motivo de não clicar.
 public static string ClickAt(int x, int y, uint pid) {
  if (PidAt(x, y) != pid) return "o ponto não é do app";
  POINT before; GetCursorPos(out before);
  SetCursorPos(x, y); Thread.Sleep(120);
  if (PidAt(x, y) != pid) { SetCursorPos(before.X, before.Y); return "a janela no ponto mudou"; }
  mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(60); mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
  Thread.Sleep(120); SetCursorPos(before.X, before.Y);
  return "ok"; }
 // Janelas de primeiro nível do processo (inclui as que têm dono, como as caixas Abrir e Salvar).
 public static IntPtr[] TopWindows(uint pid) {
  var list = new List<IntPtr>();
  EnumWindows(delegate (IntPtr h, IntPtr l) { uint p; GetWindowThreadProcessId(h, out p); if (p == pid) list.Add(h); return true; }, IntPtr.Zero);
  return list.ToArray(); }
 public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, s.Capacity); return s.ToString(); }
 public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, s.Capacity); return s.ToString(); }
 // O processo dono da janela que está no ponto da tela.
 public static uint PidAt(int x, int y) { POINT p; p.X = x; p.Y = y; uint pid; GetWindowThreadProcessId(WindowFromPoint(p), out pid); return pid; }
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; } }

// Arrasta um arquivo até (x, y) sem apertar o botão do mouse: começa um arrasto do Windows (OLE) com o cursor já no
// alvo, mexe o cursor 1 px a cada 50 ms para o Windows atualizar o alvo e, depois de holdMs, solta (Drop). A cada
// QueryContinueDrag a decisão sai do cursor de verdade: fora do ponto (mais de 2 px) ou numa janela de outro processo
// que não o app (pid), o arrasto é cancelado e nada é solto; o tempo esgotado também cancela. A tremida para quando o
// cursor sai do ponto (não puxa o cursor de volta) e nunca mexe nele depois do fim (flag done, sob trava). Numa thread
// STA própria; devolve o efeito final, "cancelado: ...", "travou" ou "erro: ...".
public static class Q65Drop {
 public static string Drop(string path, int x, int y, uint pid, int holdMs, int timeoutMs) {
  string result = "nao rodou";
  Thread t = new Thread(delegate () {
   Stopwatch sw = Stopwatch.StartNew();
   object gate = new object();
   bool done = false;
   string cancelled = null;
   System.Threading.Timer jiggle = null;
   try {
    Application.OleRequired();
    Control source = new Control();
    source.QueryContinueDrag += delegate (object sender, QueryContinueDragEventArgs e) {
     Q65Win.POINT c; Q65Win.GetCursorPos(out c);
     bool here = Math.Abs(c.X - x) <= 2 && Math.Abs(c.Y - y) <= 2 && Q65Win.PidAt(c.X, c.Y) == pid;
     if (e.EscapePressed) { cancelled = "Esc"; e.Action = DragAction.Cancel; }
     else if (!here) { cancelled = "o cursor saiu do ponto"; e.Action = DragAction.Cancel; }
     else if (sw.ElapsedMilliseconds > timeoutMs) { cancelled = "tempo esgotado"; e.Action = DragAction.Cancel; }
     else e.Action = sw.ElapsedMilliseconds < holdMs ? DragAction.Continue : DragAction.Drop;
    };
    DataObject data = new DataObject();
    System.Collections.Specialized.StringCollection files = new System.Collections.Specialized.StringCollection();
    files.Add(path);
    data.SetFileDropList(files);
    int n = 0;
    Q65Win.SetCursorPos(x, y);
    jiggle = new System.Threading.Timer(delegate (object state) {
     lock (gate) {
      if (done || sw.ElapsedMilliseconds > timeoutMs + 1000) return;
      Q65Win.POINT c; Q65Win.GetCursorPos(out c);
      if (Math.Abs(c.X - x) > 2 || Math.Abs(c.Y - y) > 2) { done = true; return; }
      n++; Q65Win.SetCursorPos(x + (n % 2), y);
     }
    }, null, 50, 50);
    DragDropEffects effect = source.DoDragDrop(data, DragDropEffects.Copy);
    result = cancelled != null ? "cancelado: " + cancelled : effect.ToString();
   }
   catch (Exception ex) { result = "erro: " + ex.Message; }
   finally {
    lock (gate) { done = true; }
    if (jiggle != null) jiggle.Dispose();
   }
  });
  t.SetApartmentState(ApartmentState.STA);
  t.IsBackground = true;
  t.Start();
  if (!t.Join(timeoutMs + 5000)) return "travou";
  return result; } }

// Imitação mínima de GET /releases do GitHub, só em 127.0.0.1, numa porta livre escolhida pelo Windows. Responde o JSON
// dado em /releases (com "http://127.0.0.1:0/" trocado pela porta de verdade), GET /dl/<nome> só para os arquivos dados
// em Serve (o instalador falso, de bytes aleatórios, dos casos de assinatura, com o .sha256 e o .sig) e 404 no resto;
// guarda a primeira linha e o User-Agent de cada pedido.
public sealed class Q65Releases : IDisposable {
 private readonly TcpListener _listener;
 private readonly byte[] _body;
 private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
 private readonly List<string> _requests = new List<string>();
 private volatile bool _stopped;
 public int Port { get; private set; }
 public Q65Releases(string json) {
  _listener = new TcpListener(IPAddress.Loopback, 0);
  _listener.Start();
  Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
  _body = Encoding.UTF8.GetBytes(json.Replace("http://127.0.0.1:0/", "http://127.0.0.1:" + Port + "/"));
  Thread t = new Thread(Loop); t.IsBackground = true; t.Start(); }
 public bool Running { get { return !_stopped; } }
 public string[] Requests() { lock (_requests) { return _requests.ToArray(); } }
 public void Serve(string name, byte[] bytes) { lock (_files) { _files[name] = bytes; } }
 private void Loop() {
  while (!_stopped) {
   TcpClient client;
   try { client = _listener.AcceptTcpClient(); } catch { return; }
   try { Answer(client); } catch { } finally { client.Close(); } } }
 private void Answer(TcpClient client) {
  client.ReceiveTimeout = 5000; client.SendTimeout = 5000;
  NetworkStream stream = client.GetStream();
  StringBuilder head = new StringBuilder();
  int b;
  while (head.Length < 16384 && (b = stream.ReadByte()) >= 0) {
   head.Append((char)b);
   if (head.Length >= 4 && head.ToString(head.Length - 4, 4) == "\r\n\r\n") break; }
  string[] lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None);
  string first = lines.Length > 0 ? lines[0] : "";
  string agent = "";
  foreach (string line in lines) { if (line.StartsWith("User-Agent:", StringComparison.OrdinalIgnoreCase)) agent = line.Substring(11).Trim(); }
  lock (_requests) { _requests.Add(first + " | " + agent); }
  string[] parts = first.Split(' ');
  bool ok = parts.Length >= 2 && parts[0] == "GET" && (parts[1] == "/releases" || parts[1].StartsWith("/releases?"));
  byte[] file = null;
  if (!ok && parts.Length >= 2 && parts[0] == "GET" && parts[1].StartsWith("/dl/")) {
   lock (_files) { _files.TryGetValue(parts[1].Substring(4), out file); } }
  byte[] body = file ?? (ok ? _body : Encoding.UTF8.GetBytes("{\"message\":\"Not Found\"}"));
  string type = file != null ? "application/octet-stream" : "application/json; charset=utf-8";
  byte[] header = Encoding.ASCII.GetBytes("HTTP/1.1 " + (ok || file != null ? "200 OK" : "404 Not Found")
   + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
  stream.Write(header, 0, header.Length); stream.Write(body, 0, body.Length); stream.Flush(); }
 public void Dispose() { _stopped = true; try { _listener.Stop(); } catch { } } }
'@
Add-Type -TypeDefinition $q65 -ReferencedAssemblies @([System.Windows.Forms.Control].Assembly.Location, [System.Drawing.Point].Assembly.Location)
[Q65Win]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]; $Walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
$utf8 = New-Object System.Text.UTF8Encoding($false)
$Marker = "pitwall-qa-releases"

# --- Registro ------------------------------------------------------------------------------------------------------
$script:results = New-Object System.Collections.Generic.List[string]
$script:caseName = ""
function Say([string]$text) { Write-Host $text }
function Step([string]$what, [bool]$ok, [string]$detail = "") {
  $line = "{0} · {1} · {2}{3}" -f $(if ($ok) { "PASSOU" } else { "FALHOU" }), $script:caseName, $what, $(if ($detail) { " ($detail)" } else { "" })
  $script:results.Add($line); Say $line
}
function ReadShared([string]$path) {
  if (-not $path -or -not (Test-Path -LiteralPath $path)) { return @() }
  $fs = [IO.File]::Open($path, 'Open', 'Read', 'ReadWrite')
  try { $reader = New-Object IO.StreamReader($fs, [Text.Encoding]::UTF8); return @($reader.ReadToEnd() -split "`r?`n" | Where-Object { $_ }) }
  finally { $fs.Dispose() }
}
function AppLog {
  $dir = Join-Path $script:data "logs"
  if (-not (Test-Path -LiteralPath $dir)) { return @() }
  foreach ($file in Get-ChildItem -LiteralPath $dir -Filter *.log) { ReadShared $file.FullName }
}
function AppHas([string]$pattern) { @(AppLog | Where-Object { $_ -match $pattern }).Count -gt 0 }
function AppCount([string]$pattern) { @(AppLog | Where-Object { $_ -match $pattern }).Count }

# --- Arquivos de teste: settings.json, perfis, .pwhud e releases (só na pasta temporária do caso) --------------------
$overlaysOff = (@("standings", "relative", "inputs", "fuel", "session", "delta", "radar", "map", "sectors") | ForEach-Object { """$_"": { ""enabled"": false, ""showIn"": ""Practice, Qualify, Race"", ""scale"": 1.0, ""opacityOverride"": null, ""placement"": null }" }) -join ", "
# O idioma e o tema de -Language e -Theme (padrão Português e escuro; os textos vêm do .resx do mesmo idioma), janela
# grande, sem lembrete de apoio, atualização automática DESLIGADA (com ela ligada, "há versão nova" começa o download
# sozinho), fechar pelo X sai do app.
function SettingsJson([string]$active = "Padrão", [string]$backupJson = '{ "auto": false }', [string]$channel = "Stable", [string]$user = "", [int]$schema = 2) {
  '{ "schemaVersion": ' + $schema + ', "onboardingDone": true, "userName": "' + $user + '", "language": "' + $Language + '", "theme": "' + $Theme + '", "windowSize": "Largest", "activeProfile": "' + $active + '", "startup": { "startWithWindows": false, "startMinimized": false, "closeToTray": false }, "updates": { "auto": false, "channel": "' + $channel + '" }, "notifications": { "updates": false, "supportReminder": false, "backupCreated": false }, "backup": ' + $backupJson + ' }'
}
function ProfileJson([string]$name, [int]$schema = $profileSchema, [string]$extra = "") {
  '{ "schemaVersion": ' + $schema + ', "name": "' + $name + '", "overlays": { ' + $overlaysOff + ' }' + $(if ($extra) { ", " + $extra } else { "" }) + ' }'
}
function ManifestJson([string]$version, [int]$schema, [string[]]$names, [string]$active, [string]$contents = "All", [string]$format = "pitwall-hud-backup") {
  $list = ($names | ForEach-Object { '"' + $_ + '"' }) -join ", "
  '{ "format": "' + $format + '", "schemaVersion": ' + $schema + ', "appVersion": "' + $version + '", "createdUtc": "2026-11-10T12:00:00Z", "kind": "Export", "note": null, "contents": "' + $contents + '", "profiles": [' + $list + '], "activeProfile": "' + $active + '" }'
}
# Um .pwhud (zip) com as entradas dadas (nome dentro do zip → texto).
function New-Pwhud([string]$path, $entries) {
  $fs = [IO.File]::Open($path, 'Create', 'Write', 'None')
  try {
    $zip = New-Object IO.Compression.ZipArchive($fs, [IO.Compression.ZipArchiveMode]::Create)
    try {
      foreach ($entryName in @($entries.Keys)) {
        $writer = New-Object IO.StreamWriter($zip.CreateEntry($entryName).Open(), $utf8)
        try { $writer.Write([string]$entries[$entryName]) } finally { $writer.Dispose() }
      }
    }
    finally { $zip.Dispose() }
  }
  finally { $fs.Dispose() }
}
# Bytes que não são zip.
function New-Garbage([string]$path, [int]$seed) {
  $bytes = New-Object byte[] 2048
  (New-Object Random $seed).NextBytes($bytes)
  [IO.File]::WriteAllBytes($path, $bytes)
}
function Write-Settings([string]$json) { [IO.File]::WriteAllText((Join-Path $script:data "settings.json"), $json, $utf8) }
function Write-Profile([string]$name, [string]$extra = "") { [IO.File]::WriteAllText((Join-Path $script:data "profiles\$name.json"), (ProfileJson $name $profileSchema $extra), $utf8) }
# O arquivo de layout usado nos casos de importar: "Padrão" e "Endurance", ativo "Endurance", com configurações gerais e
# o nome "Piloto Importado".
function New-LayoutFile([string]$path) {
  New-Pwhud $path ([ordered]@{
      "manifest.json"    = (ManifestJson $appVersion 1 @("Padrão", "Endurance") "Endurance")
      "settings.json"    = (SettingsJson "Endurance" '{ "auto": false }' "Stable" "Piloto Importado")
      "profiles/1.json" = (ProfileJson "Padrão")
      "profiles/2.json" = (ProfileJson "Endurance")
    })
}
# Releases no formato da API do GitHub (snake_case, como o UpdateClient lê), com o instalador, o .sha256 e o .sig
# (assinatura Ed25519, L.30). Nos casos sem download, os links e a página apontam para a porta 1: mesmo que algo
# pedisse o download, ele não acontece. Nos casos de assinatura ($local), os links vão para o servidor deste roteiro
# ("http://127.0.0.1:0/", trocado pela porta dele), que serve um instalador falso de bytes aleatórios; sem $sig, a
# release sai sem o .sig.
function ReleaseItem([string]$tag, [bool]$pre, [bool]$local = $false, [bool]$sig = $true) {
  $version = $tag.TrimStart('v'); $setup = "PitWallHUD-Setup-$version.exe"
  $base = if ($local) { "http://127.0.0.1:0/" } else { $DeadUrl }
  $assets = @(
    [ordered]@{ name = $setup; browser_download_url = $base + "dl/" + $setup; size = $(if ($local) { $FakeInstaller.Length } else { 1000 }) },
    [ordered]@{ name = $setup + ".sha256"; browser_download_url = $base + "dl/" + $setup + ".sha256"; size = 64 }
  )
  if ($sig) { $assets += [ordered]@{ name = $setup + ".sig"; browser_download_url = $base + "dl/" + $setup + ".sig"; size = 89 } }
  [ordered]@{
    tag_name = $tag; name = $version; body = "Release falsa do roteiro tools/qa ($Marker)"; draft = $false; prerelease = $pre
    html_url = $DeadUrl + "releases/" + $tag
    assets   = $assets
  }
}
function ReleasesJson([string]$mode) {
  $items = switch ($mode) {
    "current" { @((ReleaseItem ("v" + $appVersion) $false), (ReleaseItem "v0.0.1" $false)) }
    "signed" { @((ReleaseItem "v99.0.0" $false $true)) }
    "badsig" { @((ReleaseItem "v99.0.0" $false $true)) }
    "unsigned" { @((ReleaseItem "v99.0.0" $false $true $false)) }
    default { @((ReleaseItem "v99.1.0-beta.1" $true), (ReleaseItem "v99.0.0" $false)) }
  }
  # @(): com uma release só, o $items deixa de ser lista, e o ConvertTo-Json do PS 5.1 geraria um objeto, não a lista
  # que a API do GitHub devolve (o UpdateClient lê List<Release>: daria "Failed"; tela da L.30, 25/11).
  ConvertTo-Json -InputObject @($items) -Depth 6 -Compress
}
# O instalador falso dos casos de assinatura: bytes aleatórios (não é um programa; nunca é aberto: o roteiro não clica
# em "Instalar agora", e com "Atualizar automaticamente" desligado o app não instala ao fechar).
$FakeInstaller = New-Object byte[] 65536
(New-Object Random 3030).NextBytes($FakeInstaller)
function ReadJson([string]$path) {
  try { return ([IO.File]::ReadAllText($path, [Text.Encoding]::UTF8) | ConvertFrom-Json) } catch { return $null }
}
function ReadSettings { ReadJson (Join-Path $script:data "settings.json") }
function ActiveProfile { $j = ReadSettings; if ($j) { [string]$j.activeProfile } else { "" } }
function ProfileFile([string]$name) { Join-Path $script:data "profiles\$name.json" }
function ProfileNames {
  $dir = Join-Path $script:data "profiles"
  if (-not (Test-Path -LiteralPath $dir)) { return @() }
  @(Get-ChildItem -LiteralPath $dir -Filter *.json | ForEach-Object { $j = ReadJson $_.FullName; if ($j -and $j.name) { [string]$j.name } else { "?" + $_.Name } } | Sort-Object)
}
function ProfilesAre([string[]]$expected) {
  $now = @(ProfileNames); $want = @($expected | Sort-Object)
  if ($now.Count -ne $want.Count) { return $false }
  for ($i = 0; $i -lt $now.Count; $i++) { if ($now[$i] -cne $want[$i]) { return $false } }
  return $true
}
function ProfileList { "agora: " + (@(ProfileNames) -join ", ") }
function CarsOf([string]$name) { $j = ReadJson (ProfileFile $name); if ($j -and $j.autoSwitchCars) { @($j.autoSwitchCars) } else { @() } }
function BackupFiles([string]$tag) {
  $dir = Join-Path $script:data "backups"
  if (-not (Test-Path -LiteralPath $dir)) { return @() }
  @(Get-ChildItem -LiteralPath $dir -Filter "pitwallhud-*-$tag*.pwhud")
}
function AllBackupFiles {
  $dir = Join-Path $script:data "backups"
  if (-not (Test-Path -LiteralPath $dir)) { return @() }
  @(Get-ChildItem -LiteralPath $dir -File)
}

# --- Ferramentas ---------------------------------------------------------------------------------------------------
# Janela escondida e saída redirecionada: o InstallerTool troca a página de código do console, e assim não troca a deste.
function Run-Tool([string]$exe, [string[]]$argv) {
  $psi = New-Object System.Diagnostics.ProcessStartInfo $exe
  $psi.Arguments = ($argv | ForEach-Object { '"' + $_ + '"' }) -join ' '
  $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
  $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true
  $psi.StandardOutputEncoding = [Text.Encoding]::UTF8; $psi.StandardErrorEncoding = [Text.Encoding]::UTF8
  $proc = [Diagnostics.Process]::Start($psi)
  $errTask = $proc.StandardError.ReadToEndAsync()
  $out = $proc.StandardOutput.ReadToEnd()
  $proc.WaitForExit(30000) | Out-Null
  [pscustomobject]@{ Code = $proc.ExitCode; Out = $out; Err = $errTask.Result }
}
# Casos de assinatura (L.30): uma chave de TESTE nova na pasta do caso (installer-keygen: a privada fica no arquivo, só a
# pública volta na saída) e, no badsig, outra; o .sig do instalador falso assinado pela do caso (no badsig, pela outra;
# no unsigned, nenhum) e os arquivos no servidor do roteiro. A pública da chave do caso vai ao app por PITWALL_UPDATE_KEY.
# A pasta do caso, com as chaves, é apagada no fim.
function Serve-SignedRelease([string]$mode) {
  $keys = Join-Path $script:work "chaves-de-teste"
  $caseKey = Join-Path $keys "instalador-teste.key"
  $r = Run-Tool $toolExe @("installer-keygen", "--out", $caseKey)
  $m = [regex]::Match($r.Out, "Chave pública do instalador: (\S+)")
  if ($r.Code -ne 0 -or -not $m.Success) { throw "InstallerTool installer-keygen falhou (código $($r.Code)): $($r.Err)" }
  $script:testPublic = $m.Groups[1].Value
  $signer = $caseKey
  if ($mode -eq "badsig") {
    $signer = Join-Path $keys "outra-chave-teste.key"
    $r = Run-Tool $toolExe @("installer-keygen", "--out", $signer)
    if ($r.Code -ne 0) { throw "InstallerTool installer-keygen (a outra chave) falhou (código $($r.Code)): $($r.Err)" }
  }
  $setup = "PitWallHUD-Setup-99.0.0.exe"
  $file = Join-Path $script:work $setup
  [IO.File]::WriteAllBytes($file, $FakeInstaller)
  $sha = [Security.Cryptography.SHA256]::Create()
  try { $hash = ([BitConverter]::ToString($sha.ComputeHash($FakeInstaller)) -replace '-', '').ToLowerInvariant() } finally { $sha.Dispose() }
  $script:releases.Serve($setup, $FakeInstaller)
  $script:releases.Serve("$setup.sha256", $utf8.GetBytes("$hash  $setup`n"))
  $what = "sem .sig"
  if ($mode -ne "unsigned") {
    $r = Run-Tool $toolExe @("installer-sign", "--private", $signer, "--file", $file, "--version", "99.0.0")
    if ($r.Code -ne 0 -or -not (Test-Path -LiteralPath "$file.sig")) { throw "InstallerTool installer-sign falhou (código $($r.Code)): $($r.Err)" }
    $script:releases.Serve("$setup.sig", [IO.File]::ReadAllBytes("$file.sig"))
    $what = if ($mode -eq "badsig") { ".sig de OUTRA chave de teste" } else { ".sig da chave de teste do caso" }
  }
  Step "release 99.0.0 de teste: instalador falso de $($FakeInstaller.Length) bytes, .sha256 e $what" $true
}
function IsOurServer {
  if (-not $script:releases -or -not $script:releases.Running) { return $false }
  $wc = New-Object Net.WebClient
  $wc.Proxy = $null; $wc.Encoding = [Text.Encoding]::UTF8; $wc.Headers.Add("User-Agent", "pitwall-qa")
  try { return ($wc.DownloadString("http://127.0.0.1:$($script:releases.Port)/releases") -match $Marker) } catch { return $false } finally { $wc.Dispose() }
}
# O ambiente do app: pasta temporária, memória do simulador e atualizações na porta 1 ou no servidor
# deste roteiro. Conferido antes de abrir o app e antes do "Verificar atualizações".
function Assert-AppEnv([string]$what) {
  $envs = $script:psi.EnvironmentVariables
  if ($envs["PITWALL_DATA_DIR"] -cne $script:data -or (IsRealData $envs["PITWALL_DATA_DIR"])) { throw "ABORTADO antes de '$what': PITWALL_DATA_DIR do app é '$($envs["PITWALL_DATA_DIR"])'" }
  if ($envs["PITWALL_SDK_SUFFIX"] -cne "-sim") { throw "ABORTADO antes de '$what': PITWALL_SDK_SUFFIX do app é '$($envs["PITWALL_SDK_SUFFIX"])'" }
  $upd = $envs["PITWALL_UPDATE_URL"]
  $allowedUpd = @($DeadUrl + "releases")
  if ($script:releases) { $allowedUpd += "http://127.0.0.1:$($script:releases.Port)/releases" }
  if ($allowedUpd -cnotcontains $upd) { throw "ABORTADO antes de '$what': PITWALL_UPDATE_URL do app é '$upd'" }
  if ($upd -cne ($DeadUrl + "releases") -and -not (IsOurServer)) { throw "ABORTADO antes de '$what': o servidor de releases do roteiro não respondeu" }
  # A chave pública do instalador que o app Debug aceita a mais: só a de teste do caso de assinatura, senão nenhuma.
  if ([string]$envs["PITWALL_UPDATE_KEY"] -cne [string]$script:testPublic) { throw "ABORTADO antes de '$what': PITWALL_UPDATE_KEY do app não é a chave de teste do caso" }
  if (PortOpen 1) { throw "ABORTADO antes de '$what': a porta 1 respondeu" }
  if ($script:app -and $script:app.HasExited) { throw "o app fechou antes de '$what'" }
}
# Antes do "Verificar atualizações": o ambiente e "Atualizar automaticamente" desligado no settings.json (ligado, a
# versão nova seria baixada sozinha).
function Assert-UpdateSafe([string]$what) {
  Assert-AppEnv $what
  $j = ReadSettings
  if (-not $j -or $j.updates.auto -ne $false) { throw "ABORTADO antes de '$what': 'Atualizar automaticamente' não está desligado no settings.json" }
}
# O simulador do SDK, só na memória -sim, sem janela; para no fim do caso.
function Start-Sim {
  if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { throw "iRacing aberto: o simulador não abre" }
  if (Get-Process -Name "SdkSimulator" -ErrorAction SilentlyContinue) { throw "SdkSimulator já aberto" }
  $psi = New-Object System.Diagnostics.ProcessStartInfo $simExe
  $psi.Arguments = "240 1 85"
  $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true; $psi.WorkingDirectory = Split-Path -Parent $simExe
  $psi.EnvironmentVariables["PITWALL_SDK_SUFFIX"] = "-sim"
  $script:sim = [Diagnostics.Process]::Start($psi)
}

# --- UI Automation -------------------------------------------------------------------------------------------------
function WaitFor([scriptblock]$Until, [int]$TimeoutMs = 10000) {
  $sw = [Diagnostics.Stopwatch]::StartNew()
  do {
    try { if (& $Until) { return $true } } catch { }
    Start-Sleep -Milliseconds 250
  } while ($sw.ElapsedMilliseconds -lt $TimeoutMs)
  return $false
}
function Cond($prop, $value) { New-Object System.Windows.Automation.PropertyCondition($prop, $value) }
# Elementos com tamanho: os recolhidos (Collapsed) ficam de fora; os que estão fora da rolagem, não.
function Shown($el) {
  try { $r = $el.Current.BoundingRectangle; return ((-not $r.IsEmpty) -and $r.Width -gt 0 -and $r.Height -gt 0) } catch { return $false }
}
function Named($scope, [string]$name, $type = $null) {
  $found = $scope.FindAll($TS::Descendants, (Cond $AE::NameProperty $name))
  @($found | Where-Object { (Shown $_) -and ($null -eq $type -or $_.Current.ControlType.Id -eq $type.Id) })
}
function HasText($scope, [string]$text) { @(Named $scope $text).Count -gt 0 }
# O texto fora de um controle do tipo dado (ex.: a nota de uma linha com o mesmo texto de uma pílula).
function TextOutside($scope, [string]$text, $type) { @(Named $scope $text | Where-Object { -not (Ancestor $_ $type 3) }) }
# Os nomes visíveis da janela que casam com o padrão (regex).
function Matching($scope, [string]$pattern) {
  @($scope.FindAll($TS::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { (Shown $_) -and $_.Current.Name -match $pattern } | ForEach-Object { $_.Current.Name })
}
function HasMatch($scope, [string]$pattern) { @(Matching $scope $pattern).Count -gt 0 }
# Um texto do .resx com {0}, {1}… vira um padrão: os valores dados entram literais, os outros casam com qualquer coisa.
function FormatPattern([string]$template, [hashtable]$known = @{}) {
  $parts = [regex]::Split($template, '(\{\d+\})')
  $out = foreach ($part in $parts) {
    if ($part -match '^\{(\d+)\}$') { $i = [int]$Matches[1]; if ($known.ContainsKey($i)) { [regex]::Escape([string]$known[$i]) } else { '.*' } }
    else { [regex]::Escape($part) }
  }
  '^' + ($out -join '') + '$'
}
# Nada de clicar no que abre caixa do Windows, navegador, pasta ou download. O "Baixar e instalar" só pelo
# PressDownload, nos casos de assinatura.
$forbidden = @($T["Bkp.ExportAll"], $T["Bkp.ExportCurrent"], $T["Bkp.ChangeFolder"], $T["Settings.OpenFolder"], $T["Bkp.Drop"],
  $T["Bkp.ShowFile"], $T["About.Update.Download"], $T["About.Update.Install"], $T["About.Update.Notes"], $T["About.AutoUpdate"],
  $T["About.Update.DownloadPage"])
function Guard($el) {
  if (-not $el) { throw "elemento não encontrado" }
  $n = [string]$el.Current.Name
  if ($forbidden -contains $n) { throw "ABORTADO: o roteiro não clica em '$n'" }
}
function Press($el) { Guard $el; $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
# "Baixar e instalar", só num caso de assinatura e depois de conferir de novo o ambiente do app (a chave de teste do caso
# e o servidor do roteiro), o "Atualizar automaticamente" desligado e que todo link da release é deste servidor.
function PressDownload($win) {
  if ($signatureCases -notcontains $script:caseName) { throw "ABORTADO: '$($T['About.Update.Download'])' só nos casos de assinatura" }
  Assert-UpdateSafe "Baixar e instalar"
  $port = $script:releases.Port
  $wc = New-Object Net.WebClient
  $wc.Proxy = $null; $wc.Encoding = [Text.Encoding]::UTF8; $wc.Headers.Add("User-Agent", "pitwall-qa")
  try { $json = $wc.DownloadString("http://127.0.0.1:$port/releases") } finally { $wc.Dispose() }
  $links = @([regex]::Matches($json, '"browser_download_url":"([^"]+)"') | ForEach-Object { $_.Groups[1].Value })
  if ($links.Count -eq 0 -or @($links | Where-Object { -not $_.StartsWith("http://127.0.0.1:$port/dl/", [StringComparison]::Ordinal) }).Count -gt 0) {
    throw "ABORTADO antes de 'Baixar e instalar': link fora do servidor do roteiro ($($links -join ', '))"
  }
  $el = Button $win "About.Update.Download"
  if (-not $el -or [string]$el.Current.Name -cne $T["About.Update.Download"]) { throw "'$($T['About.Update.Download'])' não encontrado" }
  $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function SetText($el, [string]$text) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text) }
function ReadValue($el) {
  try { return [string]$el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value } catch { return $null }
}
function ToggleOn($el) { [string]$el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq "On" }
function SetToggle($el, [bool]$on) {
  Guard $el
  $tp = $el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
  if (([string]$tp.Current.ToggleState -eq "On") -ne $on) { $tp.Toggle() }
}
# O nome pode estar no próprio controle ou só no texto de dentro: sobe até achar o tipo pedido.
function Ancestor($el, $type, [int]$levels) {
  $p = $el
  for ($i = 0; $i -le $levels -and $p; $i++) {
    if ($p.Current.ControlType.Id -eq $type.Id) { return $p }
    $p = $Walker.GetParent($p)
  }
  return $null
}
function ButtonsNamed($win, [string]$text) {
  $seen = @{}
  foreach ($el in @(Named $win $text)) {
    $b = Ancestor $el $CT::Button 2
    if (-not $b) { continue }
    $id = [string]::Join(",", $b.GetRuntimeId())
    if (-not $seen.ContainsKey($id)) { $seen[$id] = $true; $b }
  }
}
function Buttons($win, [string]$key) { ButtonsNamed $win $T[$key] }
function Button($win, [string]$key) { @(Buttons $win $key) | Select-Object -First 1 }
function RadioFor($win, [string]$text) {
  foreach ($el in @(Named $win $text)) { $r = Ancestor $el $CT::RadioButton 6; if ($r) { return $r } }
  return $null
}
function SelectRadio($win, [string]$text) {
  $r = RadioFor $win $text
  if (-not $r -or -not $r.Current.IsEnabled) { return $false }
  $r.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
  return $true
}
function CenterY($el) { $r = $el.Current.BoundingRectangle; $r.Y + $r.Height / 2 }
# O botão da mesma linha de um elemento (o mais perto na vertical, até $tolerance px).
function NearestButton($win, $anchor, [string]$key, [int]$tolerance) {
  if (-not $anchor) { return $null }
  $ay = CenterY $anchor
  $best = $null; $bestD = [double]::MaxValue
  foreach ($b in @(Buttons $win $key)) { $dist = [Math]::Abs((CenterY $b) - $ay); if ($dist -lt $bestD) { $bestD = $dist; $best = $b } }
  if ($bestD -le $tolerance) { return $best }
  return $null
}
# O botão da linha de uma lista (perfis, backups) pelo texto da linha: o texto fora de botões (o nome do perfil nas
# pílulas é um botão e fica de fora).
function RowButton($win, [string]$rowText, [string]$key, [int]$tolerance = 25) {
  foreach ($anchor in @(Named $win $rowText | Where-Object { -not (Ancestor $_ $CT::Button 2) })) {
    $b = NearestButton $win $anchor $key $tolerance
    if ($b) { return $b }
  }
  return $null
}
function AppWindows { $AE::RootElement.FindAll($TS::Children, (Cond $AE::ProcessIdProperty $script:app.Id)) }
function MainWindow {
  $script:mainWin = $null
  WaitFor { $script:mainWin = AppWindows | Where-Object { $_.Current.Name -eq $T["App.Name"] } | Select-Object -First 1; $null -ne $script:mainWin } 30000 | Out-Null
  $script:mainWin
}
# Menu lateral: o texto do item fica dentro de um RadioButton; Select() é o clique.
function Go($win, [string]$navKey, [string]$readyText) {
  $radio = RadioFor $win $T[$navKey]
  if (-not $radio) { return $false }
  $radio.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
  return (WaitFor { HasText $win $readyText } 8000)
}
# O botão de confirmar fica na mesma linha do "Cancelar" e à esquerda dele (Restaurar).
function ConfirmBeside($win, [string]$key) {
  foreach ($cancel in @(Buttons $win "Common.Cancel")) {
    $c = $cancel.Current.BoundingRectangle; $cy = $c.Y + $c.Height / 2
    $hit = @(Buttons $win $key) | Where-Object { $r = $_.Current.BoundingRectangle; [Math]::Abs(($r.Y + $r.Height / 2) - $cy) -lt 10 -and $r.X -lt $c.X } | Select-Object -First 1
    if ($hit) { return $hit }
  }
  return $null
}
function Scroller($win) {
  $best = $null; $area = 0
  foreach ($el in $win.FindAll($TS::Descendants, (Cond $AE::IsScrollPatternAvailableProperty $true))) {
    if (-not (Shown $el)) { continue }
    $r = $el.Current.BoundingRectangle
    if ($r.Width * $r.Height -gt $area) { $area = $r.Width * $r.Height; $best = $el }
  }
  if ($best) { return $best.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern) }
  return $null
}
function OnTop($win) { [Q65Win]::SetWindowPos([IntPtr]$win.Current.NativeWindowHandle, [IntPtr](-1), 0, 0, 0, 0, 0x13) | Out-Null }  # HWND_TOPMOST, sem mover, sem ativar

# --- Caixas do Windows (#32770): o roteiro não abre nenhuma; se uma aparecer, nada de foto e ela é fechada ---------------
function DialogHandles {
  if (-not $script:app -or $script:app.HasExited) { return @() }
  @([Q65Win]::TopWindows([uint32]$script:app.Id) | Where-Object { [Q65Win]::IsWindowVisible($_) -and [Q65Win]::ClassOf($_) -eq "#32770" })
}
function UiaDialog {
  # Com o app fechado (pelo X, nos casos do automático) a janela guardada já não existe: nada para procurar.
  if (-not $script:app -or $script:app.HasExited) { return $null }
  $d = AppWindows | Where-Object { $_.Current.ClassName -eq "#32770" } | Select-Object -First 1
  if ($d) { $script:dialogVia = "UI Automation, na raiz"; return $d }
  if ($script:mainWin) {
    $d = @($script:mainWin.FindAll($TS::Descendants, (Cond $AE::ClassNameProperty "#32770"))) | Select-Object -First 1
    if ($d) { $script:dialogVia = "UI Automation, filha da janela do app"; return $d }
  }
  return $null
}
# O HWND de um elemento, ou IntPtr.Zero quando ele não tem (ou o UI Automation não responde: em 2026-11-15, na parte
# 1, o [IntPtr] de um valor nulo parou o caso).
function Hwnd($el) {
  if (-not $el) { return [IntPtr]::Zero }
  try { $raw = $el.Current.NativeWindowHandle } catch { return [IntPtr]::Zero }
  if (-not $raw) { return [IntPtr]::Zero }
  return [IntPtr]$raw
}
# "aberta", "fechada" ou "desconhecido" (deu erro ao perguntar): as fotos só saem com "fechada".
function DialogState {
  try {
    if (@(DialogHandles).Count -gt 0) { return "aberta" }
    if ($null -ne (UiaDialog)) { return "aberta" }
    return "fechada"
  }
  catch { return "desconhecido" }
}
# Fecha toda #32770 visível do app (WM_CLOSE), achada pelo Win32 ou pelo UI Automation (como no activation.ps1).
function CloseDialog {
  $handles = @(DialogHandles)
  $hu = Hwnd (UiaDialog)
  if ($hu -ne [IntPtr]::Zero) { $handles += $hu }
  foreach ($h in $handles) {
    if (-not $h) { continue }
    Say "  caixa do Windows aberta: título '$([Q65Win]::TitleOf([IntPtr]$h))'; fechando (WM_CLOSE)"
    [Q65Win]::PostMessage([IntPtr]$h, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
  }
  WaitFor { (DialogState) -eq "fechada" } 5000 | Out-Null
}

# Fotos da janela principal por cima das outras; com rolagem, uma em cima (-a) e outra embaixo (-b).
$script:shotN = 0
function Shot($win, [string]$slug) {
  $state = DialogState
  if ($state -ne "fechada") { Say "foto pulada (caixa do Windows: $state): $slug"; return }
  $script:shotN++
  $h = [IntPtr]$win.Current.NativeWindowHandle
  OnTop $win
  $scroll = Scroller $win
  $scrolls = $scroll -and $scroll.Current.VerticallyScrollable
  $parts = if ($scrolls) { @("-a", "-b") } else { @("") }
  foreach ($part in $parts) {
    if ($scrolls) { $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, $(if ($part -eq "-a") { 0 } else { 100 })) }
    Start-Sleep -Milliseconds 500
    # De novo logo antes de cada foto: uma caixa pode abrir entre a primeira e a segunda.
    $state = DialogState
    if ($state -ne "fechada") { Say "foto pulada (caixa do Windows: $state): $slug$part"; continue }
    $r = New-Object Q65Win+RECT; [Q65Win]::GetWindowRect($h, [ref]$r) | Out-Null
    $file = Join-Path $S ("{0}-{1:00}-{2}{3}.png" -f $script:caseName, $script:shotN, $slug, $part)
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T); $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $bmp.Save($file); $g.Dispose(); $bmp.Dispose()
    Say "foto: $file"
  }
  if ($scrolls) { $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, 0) }
}

# --- Importar arrastando (sem a caixa Abrir) -------------------------------------------------------------------------
# Só arquivos da pasta temporária do caso. Leva a área de importar para a vista, confere que o ponto do meio dela é do
# app e da própria área (UI Automation) e faz o arrasto do Q65Drop, que confere o cursor de novo a cada passo do arrasto
# e cancela (sem soltar) se ele sair do ponto ou cair em outra janela; o cursor volta para onde estava. O motivo de um
# arrasto não feito fica em $script:dropNote.
# Se alguém mexeu no mouse (o cursor saiu do ponto) ou apertou Esc num arrasto, o cursor fica com a pessoa: o cursor
# não volta e nenhum arrasto seguinte é feito nesta rodada ($script:dragStopped), em vez de pegar o mouse até 6 vezes.
$script:dragStopped = $false
function DropFile($win, [string]$path) {
  $script:dropNote = ""
  if ($script:dragStopped) { $script:dropNote = "arrasto não feito: o mouse foi mexido num arrasto anterior"; return $false }
  $full = [IO.Path]::GetFullPath($path)
  if (-not $full.StartsWith($script:tmp + "\", [StringComparison]::OrdinalIgnoreCase) -or (IsRealData $full)) { throw "ABORTADO: o arquivo a arrastar não está na pasta temporária do caso ($full)" }
  if ((DialogState) -ne "fechada") { CloseDialog; throw "uma caixa do Windows estava aberta antes do arrasto" }
  OnTop $win
  $scroll = Scroller $win
  if ($scroll -and $scroll.Current.VerticallyScrollable) { $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, 0) }
  Start-Sleep -Milliseconds 400
  $zone = @(Named $win $T["Bkp.Drop"] $CT::Button) | Select-Object -First 1
  if (-not $zone) { $script:dropNote = "área de importar não encontrada"; return $false }
  $r = $zone.Current.BoundingRectangle
  $x = [int]($r.X + $r.Width / 2); $y = [int]($r.Y + $r.Height / 2)
  $appPid = [uint32]$script:app.Id
  if ([Q65Win]::PidAt($x, $y) -ne $appPid) { $script:dropNote = "o ponto ($x, $y) não é da janela do app: arrasto não feito"; return $false }
  $hit = $AE::FromPoint((New-Object System.Windows.Point($x, $y)))
  $onZone = $false
  for ($i = 0; $i -le 6 -and $hit; $i++) { if ($hit.Current.Name -eq $T["Bkp.Drop"]) { $onZone = $true; break }; $hit = $Walker.GetParent($hit) }
  if (-not $onZone) { $script:dropNote = "o ponto ($x, $y) não é a área de importar: arrasto não feito"; return $false }
  $before = New-Object Q65Win+POINT; [Q65Win]::GetCursorPos([ref]$before) | Out-Null
  $result = "nao rodou"
  try { $result = [Q65Drop]::Drop($full, $x, $y, $appPid, 800, 6000) }
  finally {
    $byPerson = $result.StartsWith("cancelado: o cursor saiu") -or $result -eq "cancelado: Esc"
    if ($byPerson) { $script:dragStopped = $true }
    else { [Q65Win]::SetCursorPos($before.X, $before.Y) | Out-Null }
  }
  Say "  arrastar $(Split-Path -Leaf $full) para ($x, $y): $result"
  if ((DialogState) -ne "fechada") { CloseDialog; $script:dropNote = "uma caixa do Windows abriu durante o arrasto"; return $false }
  if ($result.StartsWith("cancelado: ")) { $script:dropNote = "arrasto " + $result + $(if ($script:dragStopped) { "; os arrastos seguintes não são feitos" } else { "" }); return $false }
  if ($result -eq "travou" -or $result -eq "nao rodou" -or $result.StartsWith("erro")) { $script:dropNote = "arrasto: $result"; return $false }
  return $true
}
# Um passo de arrastar, com o motivo quando não deu (ex.: "arrasto cancelado: o cursor saiu do ponto").
function Drag($win, [string]$path, [string]$what) {
  $ok = DropFile $win $path
  Step $what $ok $script:dropNote
}

# --- Um caso: pasta nova, servidor de releases, app, passos, registro e limpeza -------------------------------------
# $opt: Update ("dead", "new", "current", "beta" ou, nos casos de assinatura,
# "signed", "unsigned" e "badsig"; padrão "dead" = porta 1).
function Run-Case([string]$name, [hashtable]$opt, [scriptblock]$prepare, [scriptblock]$body) {
  $script:caseName = $name; $script:shotN = 0; $script:app = $null; $script:psi = $null; $script:sim = $null
  $script:releases = $null; $script:mainWin = $null; $script:testPublic = ""
  $script:tmp = Join-Path $env:TEMP ("pitwall-dados-" + [Guid]::NewGuid().ToString("N"))
  $script:data = Join-Path $script:tmp "data"; $script:work = Join-Path $script:tmp "work"
  $updateMode = if ($opt["Update"]) { [string]$opt["Update"] } else { "dead" }
  Say ""; Say "=== $name · atualizações: $updateMode · pasta $script:tmp"
  try {
    # De novo antes de cada app: o jogo pode ter sido aberto durante os casos anteriores.
    if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { throw "iRacing aberto: abortado antes de abrir o app" }
    foreach ($proc in @("PitWallHUD", "SdkSimulator")) { if (Get-Process -Name $proc -ErrorAction SilentlyContinue) { throw "$proc aberto: abortado antes de abrir o app" } }
    if ((IsRealData $script:tmp) -or (IsRealData $script:data)) { throw "a pasta temporária cai na pasta de dados real" }
    New-Item -ItemType Directory -Force (Join-Path $script:data "profiles"), $script:work | Out-Null
    Write-Settings (SettingsJson)
    if ($prepare) { & $prepare }
    if ($updateMode -eq "dead") { $updateUrl = $DeadUrl + "releases" }
    else {
      $script:releases = [Q65Releases]::new((ReleasesJson $updateMode))
      $updateUrl = "http://127.0.0.1:$($script:releases.Port)/releases"
      Step "servidor de releases do roteiro no ar ($updateUrl)" (IsOurServer)
      if (@("signed", "unsigned", "badsig") -contains $updateMode) { Serve-SignedRelease $updateMode }
    }

    $psi = New-Object System.Diagnostics.ProcessStartInfo $appExe
    $psi.UseShellExecute = $false; $psi.WorkingDirectory = Split-Path -Parent $appExe
    $psi.EnvironmentVariables["PITWALL_DATA_DIR"] = $script:data
    $psi.EnvironmentVariables["PITWALL_UPDATE_URL"] = $updateUrl
    $psi.EnvironmentVariables["PITWALL_SDK_SUFFIX"] = "-sim"
    # Nada herdado do terminal: a chave de teste só no caso de assinatura.
    $psi.EnvironmentVariables.Remove("PITWALL_UPDATE_KEY")
    if ($script:testPublic) { $psi.EnvironmentVariables["PITWALL_UPDATE_KEY"] = $script:testPublic }
    $script:psi = $psi
    Assert-AppEnv "abrir o app"
    $script:app = [Diagnostics.Process]::Start($psi)
    $win = MainWindow
    if (-not $win) {
      $state = if ($script:app.HasExited) { "o app fechou (código $($script:app.ExitCode)): confira o Smart App Control e o log de eventos" } else { "o app continua aberto" }
      Step "janela principal" $false "não apareceu em 30 s; $state"
      return
    }
    Step "app aberto na pasta temporária" (WaitFor { @(AppLog).Count -gt 0 } 5000)
    & $body $win
    if ((DialogState) -ne "fechada") { CloseDialog; Step "nenhuma caixa do Windows aberta no fim" $false }
  }
  catch { Step "roteiro interrompido" $false $_.Exception.Message }
  finally {
    if ($script:app -and -not $script:app.HasExited) { $script:app.Kill(); $script:app.WaitForExit(5000) | Out-Null }
    if ($script:sim -and -not $script:sim.HasExited) { $script:sim.Kill(); $script:sim.WaitForExit(5000) | Out-Null }
    if ($script:releases) {
      $lines = [string[]]@($script:releases.Requests())
      $script:releases.Dispose()
      Say "--- servidor de releases ($($lines.Count) pedidos):"
      foreach ($line in $lines) { Say "servidor: $line" }
      [IO.File]::WriteAllLines((Join-Path $S "$name-servidor.log"), $lines, $utf8)
    }
    $appLines = [string[]]@(AppLog | Where-Object { $_ -match "Backup|Importado|restaurado|perfil|Perfil|Atualiza|Instalador|baixada|\[ERR\]|\[WRN\]|\[FTL\]" })
    Say "--- app:"
    foreach ($line in $appLines) { Say "app: $($line -replace '^\S+ ', '')" }
    [IO.File]::WriteAllLines((Join-Path $S "$name-app.log"), $appLines, $utf8)
    Start-Sleep -Milliseconds 500
    Remove-Item -LiteralPath $script:tmp -Recurse -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $script:tmp) { Say "AVISO: a pasta temporária ficou: $script:tmp" }
  }
}

# --- Backup --------------------------------------------------------------------------------------------------------
$imported = "Padrão ($($T['Bkp.ImportedSuffix']))"
$fourProfiles = @("Padrão", "Treino", "Chuva", "Noite")
$prepImport = {
  foreach ($p in $fourProfiles) { Write-Profile $p }
  New-LayoutFile (Join-Path $script:work "layout-mesclar.pwhud")
  Copy-Item -LiteralPath (Join-Path $script:work "layout-mesclar.pwhud") -Destination (Join-Path $script:work "layout-substituir.pwhud")
}
$bodyImport = {
  param($win)
  Step "ir para Backup" (Go $win "Nav.Backup" $T["Bkp.Recent"])
  Step "'$($T['Bkp.NoBackups'])'" (HasText $win $T["Bkp.NoBackups"])
  Shot $win "backup-vazio"
  Step "modo '$($T['Bkp.Merge'])'" (SelectRadio $win $T["Bkp.Merge"])
  Drag $win (Join-Path $script:work "layout-mesclar.pwhud") "arrastar layout-mesclar.pwhud para a área de importar"
  Step "prévia aberta (título layout-mesclar.pwhud)" (WaitFor { HasText $win "layout-mesclar.pwhud" } 8000)
  Step "prévia: versão $appVersion do arquivo" (HasMatch $win (FormatPattern $T["Bkp.FileInfo"] @{ 1 = $appVersion }))
  Step "prévia: '$($T['Bkp.Plan.Added'] -f "$imported, Endurance")'" (HasText $win ($T["Bkp.Plan.Added"] -f "$imported, Endurance"))
  Step "prévia: '$($T['Bkp.Plan.Renamed'] -f "Padrão → $imported")'" (HasText $win ($T["Bkp.Plan.Renamed"] -f "Padrão → $imported"))
  Step "prévia: '$($T['Bkp.Plan.General'])'" (HasText $win $T["Bkp.Plan.General"])
  Step "prévia: '$($T['Bkp.Plan.Personal'] -f 'Piloto Importado')'" (HasText $win ($T["Bkp.Plan.Personal"] -f "Piloto Importado"))
  Step "nada aplicado antes de 'Aplicar'" ((ProfilesAre $fourProfiles) -and @(AllBackupFiles).Count -eq 0) (ProfileList)
  Shot $win "previa-mesclar"
  Press (Button $win "Bkp.Apply")
  Step "mensagem '$($T['Bkp.Imported'])'" (WaitFor { HasText $win $T["Bkp.Imported"] } 8000)
  Step "perfis depois de mesclar: os 4, '$imported' e 'Endurance' (sem limite)" (WaitFor { ProfilesAre ($fourProfiles + @($imported, "Endurance")) } 5000) (ProfileList)
  Step "nome da introdução passa a ser 'Piloto Importado'" ((ReadSettings).userName -ceq "Piloto Importado")
  Step "backup de segurança antes de importar (1 arquivo)" (@(BackupFiles "antes-de-importar").Count -eq 1)
  $noteMerge = $T["Bkp.Note.BeforeImport"] -f "layout-mesclar.pwhud"
  Step "Backups recentes: '$noteMerge'" (WaitFor { HasText $win $noteMerge } 5000)
  Shot $win "mesclado"

  Step "modo '$($T['Bkp.Replace'])'" (SelectRadio $win $T["Bkp.Replace"])
  Step "descrição do Substituir tudo" (WaitFor { HasText $win $T["Bkp.ReplaceDesc"] } 3000)
  Drag $win (Join-Path $script:work "layout-substituir.pwhud") "arrastar layout-substituir.pwhud"
  Step "prévia aberta (layout-substituir.pwhud)" (WaitFor { HasText $win "layout-substituir.pwhud" } 8000)
  $removed = @(Matching $win (FormatPattern $T["Bkp.Plan.Removed"])) | Select-Object -First 1
  $allOut = $removed -and @($fourProfiles + @($imported, "Endurance") | Where-Object { -not $removed.Contains($_) }).Count -eq 0
  Step "prévia: saem os 6 perfis" ([bool]$allOut) "$removed"
  Step "prévia: '$($T['Bkp.Plan.Added'] -f 'Padrão, Endurance')'" (HasText $win ($T["Bkp.Plan.Added"] -f "Padrão, Endurance"))
  Step "prévia: '$($T['Bkp.Plan.Active'] -f 'Endurance')'" (HasText $win ($T["Bkp.Plan.Active"] -f "Endurance"))
  Shot $win "previa-substituir"
  Press (Button $win "Bkp.Apply")
  Step "mensagem '$($T['Bkp.Imported'])'" (WaitFor { HasText $win $T["Bkp.Imported"] } 8000)
  Step "perfis depois de substituir: Padrão e Endurance" (WaitFor { ProfilesAre @("Padrão", "Endurance") } 5000) (ProfileList)
  Step "perfil ativo: Endurance" ((ActiveProfile) -ceq "Endurance")
  Step "outro backup de segurança antes de importar (2 arquivos)" (@(BackupFiles "antes-de-importar").Count -eq 2)
  Shot $win "substituido"

  # Restaurar o backup de antes da primeira importação: voltam os 4 perfis e o nome vazio.
  $ask = RowButton $win $noteMerge "Bkp.Restore" 20
  Step "'$($T['Bkp.Restore'])' na linha '$noteMerge'" ($null -ne $ask)
  if ($ask) { Press $ask }
  Step "pergunta '$($T['Bkp.RestoreAsk'])'" (WaitFor { HasText $win $T["Bkp.RestoreAsk"] } 5000)
  Shot $win "confirmar-restaurar"
  $confirm = ConfirmBeside $win "Bkp.Restore"
  Step "confirmar '$($T['Bkp.Restore'])'" ($null -ne $confirm)
  if ($confirm) { Press $confirm }
  Step "mensagem de restaurado" (WaitFor { HasMatch $win (FormatPattern $T["Bkp.Restored"]) } 8000)
  Step "voltam os 4 perfis de antes" (WaitFor { ProfilesAre $fourProfiles } 5000) (ProfileList)
  Step "perfil ativo: Padrão" ((ActiveProfile) -ceq "Padrão")
  Step "nome da introdução volta a ser vazio" ([string](ReadSettings).userName -ceq "")
  Step "backup de segurança antes de restaurar (1 arquivo)" (@(BackupFiles "antes-de-restaurar").Count -eq 1)
  Shot $win "restaurado"
}

$badFiles = @("danificado.pwhud", "sem-manifesto.pwhud", "outro-formato.pwhud", "versao-nova.pwhud")
$prepBad = {
  foreach ($p in @("Padrão", "Treino")) { Write-Profile $p }
  New-Garbage (Join-Path $script:work "danificado.pwhud") 1
  New-Pwhud (Join-Path $script:work "sem-manifesto.pwhud") ([ordered]@{ "profiles/1.json" = (ProfileJson "Sem manifesto") })
  New-Pwhud (Join-Path $script:work "outro-formato.pwhud") ([ordered]@{
      "manifest.json"    = (ManifestJson $appVersion 1 @("Outro") "Outro" "All" "outro-app-backup")
      "profiles/1.json" = (ProfileJson "Outro")
    })
  New-Pwhud (Join-Path $script:work "versao-nova.pwhud") ([ordered]@{
      "manifest.json"    = (ManifestJson "9.0.0" 2 @("Futuro") "Futuro")
      "profiles/1.json" = (ProfileJson "Futuro")
    })
  # Um backup ilegível com o nome que o app usa: a lista de Backups recentes deixa ele de fora.
  New-Item -ItemType Directory -Force (Join-Path $script:data "backups") | Out-Null
  New-Garbage (Join-Path $script:data "backups\pitwallhud-20260101-000000-manual.pwhud") 2
}
$bodyBad = {
  param($win)
  Step "ir para Backup" (Go $win "Nav.Backup" $T["Bkp.Recent"])
  Step "backup ilegível da pasta fora da lista: '$($T['Bkp.NoBackups'])'" (HasText $win $T["Bkp.NoBackups"])
  $first = $true
  foreach ($file in $badFiles) {
    Drag $win (Join-Path $script:work $file) "arrastar $file"
    Step "$file`: '$($T['Bkp.Invalid'] -f $file)'" (WaitFor { HasText $win ($T["Bkp.Invalid"] -f $file) } 8000)
    Step "$file`: sem prévia nem '$($T['Bkp.Apply'])'" ($null -eq (Button $win "Bkp.Apply"))
    if ($first) { Shot $win "arquivo-invalido"; $first = $false }
  }
  Step "perfis sem mudança" (ProfilesAre @("Padrão", "Treino")) (ProfileList)
  Step "nenhum backup de segurança criado (só o ilegível na pasta)" (@(AllBackupFiles).Count -eq 1)
  Shot $win "invalidos"
}

$prepOld = {
  Write-Profile "Padrão"
  # Um perfil do esquema 1: o migrador zera a taxa própria das tabelas (passam a seguir Configurações › Desempenho).
  New-Pwhud (Join-Path $script:work "antigo.pwhud") ([ordered]@{
      "manifest.json"    = (ManifestJson "0.0.9" 1 @("Antigo") "Antigo" "ProfileParts")
      "profiles/1.json" = (ProfileJson "Antigo" 1 '"standings": { "refreshHz": 10 }, "relative": { "refreshHz": 10 }')
    })
}
$bodyOld = {
  param($win)
  Step "ir para Backup" (Go $win "Nav.Backup" $T["Bkp.Recent"])
  Step "modo '$($T['Bkp.Merge'])'" (SelectRadio $win $T["Bkp.Merge"])
  Drag $win (Join-Path $script:work "antigo.pwhud") "arrastar antigo.pwhud"
  Step "prévia aberta (antigo.pwhud)" (WaitFor { HasText $win "antigo.pwhud" } 8000)
  Step "prévia: versão 0.0.9 do arquivo" (HasMatch $win (FormatPattern $T["Bkp.FileInfo"] @{ 1 = "0.0.9" }))
  Step "prévia: '$($T['Bkp.Plan.Added'] -f 'Antigo')'" (HasText $win ($T["Bkp.Plan.Added"] -f "Antigo"))
  Step "prévia: sem as configurações gerais (o arquivo só tem o perfil)" (-not (HasText $win $T["Bkp.Plan.General"]))
  Shot $win "previa-versao-antiga"
  Press (Button $win "Bkp.Apply")
  Step "mensagem '$($T['Bkp.Imported'])'" (WaitFor { HasText $win $T["Bkp.Imported"] } 8000)
  Step "perfis: Padrão e Antigo" (WaitFor { ProfilesAre @("Padrão", "Antigo") } 5000) (ProfileList)
  $j = ReadJson (ProfileFile "Antigo")
  Step "perfil migrado para o esquema atual ($profileSchema)" ($j -and $j.schemaVersion -eq $profileSchema) "schemaVersion $($j.schemaVersion)"
  Step "taxa das tabelas volta para a padrão (0)" ($j -and $j.standings.refreshHz -eq 0 -and $j.relative.refreshHz -eq 0) "standings $($j.standings.refreshHz), relative $($j.relative.refreshHz)"
  Shot $win "versao-antiga-importada"
}

$prepAuto = { Write-Profile "Padrão"; Write-Settings (SettingsJson "Padrão" '{ "auto": true, "frequency": "Daily" }') }
$bodyAuto = {
  param($win)
  Step "backup automático diário gravado ao abrir" (WaitFor { @(BackupFiles "auto").Count -eq 1 } 10000)
  Step "ir para Backup" (Go $win "Nav.Backup" $T["Bkp.Recent"])
  # "Diário" também é a pílula da frequência: a nota da linha é o texto fora de um RadioButton.
  Step "na lista: '$($T['Bkp.Kind.Automatic'])' · '$($T['Bkp.Note.Daily'])'" ((HasText $win $T["Bkp.Kind.Automatic"]) -and @(TextOutside $win $T["Bkp.Note.Daily"] $CT::RadioButton).Count -ge 1)
  $autoSwitch = @(Named $win $T["Bkp.Auto"] $CT::CheckBox) | Select-Object -First 1
  Step "chave '$($T['Bkp.Auto'])' habilitada e ligada" ($autoSwitch -and $autoSwitch.Current.IsEnabled -and (ToggleOn $autoSwitch))
  Shot $win "automatico"
  SetToggle $autoSwitch $false
  Step "desligar grava backup.auto = false" (WaitFor { (ReadSettings).backup.auto -eq $false } 3000)
  SetToggle $autoSwitch $true
  Step "ligar grava backup.auto = true" (WaitFor { (ReadSettings).backup.auto -eq $true } 3000)
  Step "frequência '$($T['Bkp.OnClose'])'" (SelectRadio $win $T["Bkp.OnClose"])
  Step "grava backup.frequency = OnClose" (WaitFor { (ReadSettings).backup.frequency -eq "OnClose" } 3000)
  Shot $win "ao-fechar"
  $script:app.CloseMainWindow() | Out-Null
  Step "app fechou pelo X" ($script:app.WaitForExit(15000))
  Step "outro backup automático ao fechar (2 arquivos)" (WaitFor { @(BackupFiles "auto").Count -eq 2 } 5000)
}

# --- Perfis --------------------------------------------------------------------------------------------------------
# L.21 (redesenho de 2026-11-18): a fileira de perfis e a lista "Gerenciar" saíram da tela Overlays. Tudo fica no menu
# do seletor de perfil da barra de cima, e os carros da troca automática na janelinha "Editar perfil…". O menu é um
# Popup do WPF e a janelinha é uma janela com dono: as duas são janelas de primeiro nível do processo no Win32, mas não
# aparecem como filhos do desktop no UI Automation (rodada 3). A busca as acha pelo HWND (EnumWindows e FromHandle,
# OtherAppRoots), com os filhos do desktop e a árvore da principal como reserva. As ações do menu valem para o perfil ativo.
$newName = { param([int]$n) "$($T['Profiles.NewBaseName']) $n" }
$copyOf = { param([string]$name) "$name ($($T['Profiles.CopySuffix']))" }

# O seletor da barra de cima: um botão de alternar com o nome "Perfil: <nome>" (Profiles.SelectorName).
function Selector($win) {
  $pattern = FormatPattern $T["Profiles.SelectorName"]
  @($win.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty $CT::Button)) |
    Where-Object { (Shown $_) -and $_.Current.Name -match $pattern }) | Select-Object -First 1
}
# O menu aberto: a raiz que tem o botão "Novo perfil", procurada em três lugares (rodada de 2026-11-18 no a0d2f12: com a
# janela na frente e o clique dado, o roteiro não achava o menu; a hipótese é que ele abria e a busca só olhava os
# filhos do desktop). (1) Os filhos do desktop do processo, fora a principal e as caixas do Windows. (2) Cada janela de
# primeiro nível visível do processo, achada pelo Win32 (EnumWindows) e aberta pelo HWND (AutomationElement.FromHandle):
# o Popup do WPF é uma janela própria e pode não aparecer como filho do desktop. (3) A árvore da janela principal, onde o
# UI Automation pode pendurar o conteúdo do Popup pela janela dona. $script:menuWhere diz onde achou.
#
# Rodada 3 (no 6e9a8c7): o menu foi achado pelo HWND (o Popup não é filho do desktop no UI Automation; a janelinha
# "Editar perfil…", que tem dono, também não). Mas com o campo do Renomear aberto as ações do menu somem, "Novo perfil"
# inclusive, e o menu deixava de ser achado: nem o campo, nem o Salvar, nem a reabertura. O menu agora se reconhece pelo
# rodapé "Perfis: N" (antes do GR-020, "N de 5 perfis"), que fica sempre lá, ou pelo "Novo perfil".
$script:menuWhere = ""
function HasMenuButton($scope) { ($null -ne $scope) -and @(Buttons $scope "Profiles.New").Count -gt 0 }
function MainHwnd { if ($script:mainWin) { Hwnd $script:mainWin } else { [IntPtr]::Zero } }
function IsProfileMenu($scope) {
  if (-not $scope) { return $false }
  if (HasMenuButton $scope) { return $true }
  HasMatch $scope (FormatPattern $T["Profiles.Count"])
}
# As janelas visíveis do processo, fora a principal e as caixas do Windows, abertas pelo HWND (o caminho que acha o
# Popup e as janelas com dono): Hwnd, Title (o título do Win32) e El (o elemento do UI Automation).
function OtherAppRoots {
  if (-not $script:app -or $script:app.HasExited) { return @() }
  $main = MainHwnd
  foreach ($h in @([Q65Win]::TopWindows([uint32]$script:app.Id))) {
    if ($h -eq $main -or -not [Q65Win]::IsWindowVisible($h) -or [Q65Win]::ClassOf($h) -eq "#32770") { continue }
    try { $el = $AE::FromHandle($h) } catch { continue }
    [pscustomobject]@{ Hwnd = $h; Title = [Q65Win]::TitleOf($h); El = $el }
  }
}
function ProfileMenu {
  foreach ($r in @(OtherAppRoots)) {
    try { if (IsProfileMenu $r.El) { $script:menuWhere = "janela do processo pelo HWND ($($r.Hwnd))"; return $r.El } } catch { }
  }
  foreach ($w in @(AppWindows)) {
    try {
      if ($w.Current.ClassName -ne "#32770" -and $w.Current.Name -ne $T["App.Name"] -and (IsProfileMenu $w)) { $script:menuWhere = "filho do desktop"; return $w }
    }
    catch { }
  }
  if ($script:mainWin -and (HasMenuButton $script:mainWin)) { $script:menuWhere = "dentro da janela principal"; return $script:mainWin }
  return $null
}
# Abre o menu pelo seletor (Toggle do UI Automation) e devolve a raiz dele; $null se não abriu.
#
# Por que a janela vem para a frente antes (rodada de 2026-11-18 no 3f8bd03): o Popup do WPF com StaysOpen=False pega o
# mouse ao abrir e fecha assim que o perde, e com a janela do app em segundo plano ele perde na hora; o Toggle do UI
# Automation não ativa a janela, e o SetFocus dele (que roda dentro do app, por trás) é recusado pelo Windows. O roteiro
# ativa a janela por conta própria ([Q65Win]::Activate, sem mouse nem teclado).
# A ordem (rodada no a0d2f12): o seletor marcado quer dizer menu aberto (o IsChecked liga com o IsOpen). Com ele marcado
# o roteiro não desmarca nem clica, porque isso fecharia o menu que acabou de abrir; espera mais e procura de novo. Só
# com o seletor desmarcado (o Popup fechou sozinho) ele tenta de novo, e só no fim, ainda desmarcado, um clique no
# centro do seletor, conferido no app (o mouse volta para onde estava). Cada tentativa que falha grava um diagnóstico
# (MenuDiagnostics). O passo diz o caminho e o lugar onde achou ($script:menuVia).
$script:menuVia = ""
$script:menuNote = ""
function ActivateApp($win) { [Q65Win]::Activate((Hwnd $win)) }
function SelectorChecked($win) {
  $sel = Selector $win
  if (-not $sel) { return $false }
  try { ToggleOn $sel } catch { $false }
}
function WaitMenu([int]$ms) { WaitFor { $script:menu = ProfileMenu; $null -ne $script:menu } $ms }
function OpenMenu($win) {
  # Já aberto conta como aberto (sem mexer no seletor, que o fecharia).
  $menu = ProfileMenu
  if ($menu) { $script:menuVia = "já estava aberto ($script:menuWhere)"; $script:menuNote = ""; return $menu }
  $script:menuVia = ""; $script:menuNote = ""
  for ($try = 1; $try -le 3; $try++) {
    $sel = Selector $win
    if (-not $sel) { $script:menuNote = "o seletor 'Perfil: …' não foi encontrado"; MenuDiagnostics $win "seletor"; return $null }
    $active = ActivateApp $win
    Start-Sleep -Milliseconds 200
    if (-not (ToggleOn $sel)) { SetToggle $sel $true }
    if (WaitMenu 3000) { $script:menuVia = "UI Automation, tentativa $try ($script:menuWhere)"; return $script:menu }
    $checked = SelectorChecked $win
    $script:menuNote = "tentativa ${try}: janela do app na frente = $active; seletor marcado = $checked; o menu não foi achado"
    MenuDiagnostics $win "tentativa-$try"
    if ($checked) {
      # Marcado = o app diz que o menu está aberto: espera mais, sem mexer, e procura de novo.
      if (WaitMenu 3000) { $script:menuVia = "UI Automation, tentativa $try, depois de esperar ($script:menuWhere)"; return $script:menu }
      # Sem achar: desmarca para a próxima tentativa começar do zero.
      SetToggle (Selector $win) $false
      Start-Sleep -Milliseconds 300
    }
  }
  # Último recurso: o clique de verdade no centro do seletor, só com ele desmarcado (marcado, o clique fecharia o menu).
  $sel = Selector $win
  if ($sel -and -not (SelectorChecked $win)) {
    Guard $sel
    ActivateApp $win | Out-Null
    $r = $sel.Current.BoundingRectangle
    $x = [int]($r.X + $r.Width / 2); $y = [int]($r.Y + $r.Height / 2)
    # O elemento no ponto tem de ser o seletor ou estar dentro dele (UI Automation); senão, nada de clique.
    $onSelector = $false
    try {
      $p = $AE::FromPoint((New-Object System.Windows.Point($x, $y)))
      for ($i = 0; $i -le 6 -and $p; $i++) {
        if ([System.Windows.Automation.Automation]::Compare($p, $sel)) { $onSelector = $true; break }
        $p = $Walker.GetParent($p)
      }
    }
    catch { }
    $click = if ($onSelector) { [Q65Win]::ClickAt($x, $y, [uint32]$script:app.Id) } else { "o elemento no ponto ($x, $y) não é o seletor: clique não feito" }
    if ($click -eq "ok" -and (WaitMenu 4000)) {
      $script:menuVia = "clique no seletor ($script:menuWhere)"
      return $script:menu
    }
    $script:menuNote += "; clique: $click; seletor marcado depois do clique = $(SelectorChecked $win)"
    MenuDiagnostics $win "clique"
  }
  return $null
}
# Diagnóstico de uma tentativa que não achou o menu, no log do caso (<caso>-menu.log em -S) e na saída: o estado do
# seletor, a janela da frente, as janelas de primeiro nível do processo (Win32), os filhos do desktop do processo (UI
# Automation), o que cada janela visível tem por dentro pelo HWND e uma foto da tela inteira onde está o app.
function MenuDiagnostics($win, [string]$tag) {
  $lines = New-Object System.Collections.Generic.List[string]
  $lines.Add("--- diagnóstico do menu ($tag), $(Get-Date -Format 'HH:mm:ss.fff')")
  try {
    $sel = Selector $win
    $state = if ($sel) { [string]$sel.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState } else { "seletor não encontrado" }
    $lines.Add("seletor: '$(if ($sel) { $sel.Current.Name })' · IsChecked (ToggleState) = $state")
  }
  catch { $lines.Add("seletor: erro ao ler ($($_.Exception.Message))") }
  $lines.Add("janela da frente: $([Q65Win]::GetForegroundWindow()) · principal: $(MainHwnd)")
  try {
    foreach ($h in @([Q65Win]::TopWindows([uint32]$script:app.Id))) {
      $r = New-Object Q65Win+RECT; [Q65Win]::GetWindowRect($h, [ref]$r) | Out-Null
      $lines.Add(("win32 › hwnd {0} · classe '{1}' · título '{2}' · visível {3} · ({4},{5})-({6},{7})" -f $h, [Q65Win]::ClassOf($h),
        [Q65Win]::TitleOf($h), [Q65Win]::IsWindowVisible($h), $r.L, $r.T, $r.R, $r.B))
      if ([Q65Win]::IsWindowVisible($h) -and $h -ne (MainHwnd)) {
        try {
          $el = $AE::FromHandle($h)
          $names = @($el.FindAll($TS::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name } |
            Where-Object { $_ } | Select-Object -First 15)
          $lines.Add("  pelo HWND: '$($el.Current.Name)' · tipo $($el.Current.ControlType.ProgrammaticName) · $($names.Count) nomes: $($names -join ' | ')")
        }
        catch { $lines.Add("  pelo HWND: erro ($($_.Exception.Message))") }
      }
    }
  }
  catch { $lines.Add("win32: erro ($($_.Exception.Message))") }
  try {
    foreach ($el in @(AppWindows)) {
      $lines.Add(("desktop › '{0}' · classe '{1}' · tipo {2} · hwnd {3}" -f $el.Current.Name, $el.Current.ClassName,
        $el.Current.ControlType.ProgrammaticName, $el.Current.NativeWindowHandle))
    }
  }
  catch { $lines.Add("desktop: erro ($($_.Exception.Message))") }
  try {
    $novo = if ($script:mainWin) { @(Named $script:mainWin $T["Profiles.New"]).Count } else { 0 }
    $lines.Add("'$($T['Profiles.New'])' dentro da janela principal: $novo")
  }
  catch { }
  # Foto da tela inteira do monitor do app (não só da janela), com o nome da tentativa.
  try {
    $bounds = [System.Windows.Forms.Screen]::FromHandle((MainHwnd)).Bounds
    $file = Join-Path $S ("{0}-menu-{1}.png" -f $script:caseName, $tag)
    $bmp = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height; $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($bounds.X, $bounds.Y, 0, 0, $bmp.Size); $bmp.Save($file); $g.Dispose(); $bmp.Dispose()
    $lines.Add("foto da tela: $file")
  }
  catch { $lines.Add("foto da tela: erro ($($_.Exception.Message))") }
  foreach ($line in $lines) { Say "  $line" }
  try { [IO.File]::AppendAllLines((Join-Path $S "$($script:caseName)-menu.log"), [string[]]$lines, $utf8) } catch { }
}
function CloseMenu($win) {
  $sel = Selector $win
  if ($sel -and (ToggleOn $sel)) { SetToggle $sel $false }
  WaitFor { $null -eq (ProfileMenu) } 3000 | Out-Null
}
# O menu aberto para usar agora; se não está, espera um pouco e, sem ele, grava o diagnóstico e para o caso com o
# motivo (nunca vazio). Rodada 4 (no 835047e): o menu achado pelo OpenMenu tinha fechado quando o roteiro foi apertar
# "Confirmar exclusão", e o caso parou com "()" e sem diagnóstico.
function RequireMenu {
  $menu = ProfileMenu
  if ($menu) { return $menu }
  if (WaitMenu 1500) { return $script:menu }
  $why = "o menu não estava aberto quando o roteiro foi usá-lo (seletor marcado = $(SelectorChecked $script:mainWin))"
  if ($script:menuNote) { $why += "; $script:menuNote" }
  MenuDiagnostics $script:mainWin "sem-menu"
  throw "o menu do seletor de perfil não abriu ($why)"
}
# Um botão do menu aberto ("Salvar", "Cancelar", "Confirmar exclusão"…).
function MenuButton([string]$key) {
  $b = Button (RequireMenu) $key
  if (-not $b) {
    MenuDiagnostics $script:mainWin "sem-$key"
    throw "o botão '$($T[$key])' não está no menu ($script:menuWhere)"
  }
  $b
}
# Uma ação do menu (Novo perfil, Duplicar, Renomear, Editar perfil…, Excluir), com o menu aberto antes. O botão é
# procurado no menu que o OpenMenu acabou de devolver; se o menu fechou nesse meio tempo, abre de novo (duas vezes) e,
# sem o botão, para com o diagnóstico.
function MenuPress($win, [string]$key) {
  for ($i = 1; $i -le 2; $i++) {
    $menu = OpenMenu $win
    if ($menu) {
      $b = $null
      try { $b = Button $menu $key } catch { }
      if ($b) { Press $b; return }
    }
    Start-Sleep -Milliseconds 400
  }
  Press (MenuButton $key)
}
# Um perfil na lista do menu (o botão tem o nome do perfil): clicar troca e fecha o menu.
function MenuProfile($win, [string]$name) {
  OpenMenu $win | Out-Null
  $b = @(ButtonsNamed (RequireMenu) $name) | Select-Object -First 1
  if (-not $b) { MenuDiagnostics $win "sem-perfil"; throw "o perfil '$name' não está na lista do menu" }
  $b
}
# Foto com o menu aberto: a área da tela que cobre a janela principal e o menu (a união dos dois retângulos), porque o
# Popup é uma janela própria e a foto só da janela pode não pegá-lo. Com o menu fechado, diz isso, grava o diagnóstico
# e tira a foto só da janela.
function ShotMenu($win, [string]$slug) {
  $menu = ProfileMenu
  if (-not $menu) {
    Say "  foto '$slug': o menu estava fechado; foto só da janela"
    MenuDiagnostics $win "foto-$slug"
    Shot $win $slug
    return
  }
  $state = DialogState
  if ($state -ne "fechada") { Say "foto pulada (caixa do Windows: $state): $slug"; return }
  $script:shotN++
  try {
    $r = New-Object Q65Win+RECT; [Q65Win]::GetWindowRect((Hwnd $win), [ref]$r) | Out-Null
    $m = $menu.Current.BoundingRectangle
    $left = [Math]::Min($r.L, [int][Math]::Floor($m.Left)); $top = [Math]::Min($r.T, [int][Math]::Floor($m.Top))
    $right = [Math]::Max($r.R, [int][Math]::Ceiling($m.Right)); $bottom = [Math]::Max($r.B, [int][Math]::Ceiling($m.Bottom))
    Start-Sleep -Milliseconds 300
    $file = Join-Path $S ("{0}-{1:00}-{2}.png" -f $script:caseName, $script:shotN, $slug)
    $bmp = New-Object System.Drawing.Bitmap ($right - $left), ($bottom - $top); $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($left, $top, 0, 0, $bmp.Size); $bmp.Save($file); $g.Dispose(); $bmp.Dispose()
    Say "foto (janela e menu): $file"
  }
  catch { Say "  foto '$slug' com o menu: erro ($($_.Exception.Message))" }
}
# O "Confirmar exclusão" do menu aberto, ou $null (menu fechado ou sem o pedido).
function MenuConfirm { $m = ProfileMenu; if ($m) { Button $m "Profiles.ConfirmDelete" } else { $null } }
function MenuHas($win, [string]$text) { $menu = ProfileMenu; ($null -ne $menu) -and (HasText $menu $text) }
# O campo do Renomear, no lugar das ações do menu.
function MenuEdit {
  $menu = ProfileMenu
  if (-not $menu) { return $null }
  @($menu.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty $CT::Edit)) | Where-Object { Shown $_ }) | Select-Object -First 1
}
# Escreve no campo do Renomear. Primeiro pelo ValuePattern (sem teclado; o TextBox liga com UpdateSourceTrigger=
# PropertyChanged, então o Salvar já lê o texto novo) e confere lendo de volta. Se o valor não pegou, pelo teclado:
# a janela do app na frente, o foco no campo e Ctrl+A + o texto (SendKeys). $script:textVia diz o caminho.
$script:textVia = ""
function SetMenuText([string]$text) {
  $edit = MenuEdit
  if (-not $edit) { throw "o campo do '$($T['Profiles.Rename'])' não está no menu" }
  try { SetText $edit $text } catch { }
  if (WaitFor { (ReadValue (MenuEdit)) -ceq $text } 1000) { $script:textVia = "ValuePattern"; return $true }
  # O teclado só com a janela do app na frente: senão o SendKeys digitaria noutro programa.
  if (-not (ActivateApp $script:mainWin)) { $script:textVia = "teclado não usado: a janela da frente não é do app"; return $false }
  try { (MenuEdit).SetFocus() } catch { }
  Start-Sleep -Milliseconds 150
  [uint32]$fgPid = 0
  [Q65Win]::GetWindowThreadProcessId([Q65Win]::GetForegroundWindow(), [ref]$fgPid) | Out-Null
  if ($fgPid -ne [uint32]$script:app.Id) { $script:textVia = "teclado não usado: a janela da frente não é do app"; return $false }
  [System.Windows.Forms.SendKeys]::SendWait("^a" + [regex]::Replace($text, '[+^%~(){}\[\]]', '{$0}'))
  $ok = WaitFor { (ReadValue (MenuEdit)) -ceq $text } 1500
  $script:textVia = if ($ok) { "teclado (SendKeys)" } else { "nem ValuePattern nem teclado: o campo tem '$(ReadValue (MenuEdit))'" }
  return $ok
}
function RenameActive($win, [string]$to) {
  MenuPress $win "Profiles.Rename"
  if (-not (WaitFor { $null -ne (MenuEdit) } 3000)) { $script:textVia = "o campo não apareceu"; return $false }
  $typed = SetMenuText $to
  Press (MenuButton "Common.Save")
  return $typed
}
# A janelinha "Editar perfil…" do perfil ativo: o título é o nome do perfil, e ela tem "Carros da troca automática".
# Ela tem dono (a janela principal) e, como o Popup, não aparece como filho do desktop no UI Automation (rodada 3): é
# achada pelo HWND, pelo título do Win32; depois pelos filhos do desktop e pela árvore da principal.
function CarsWindow([string]$profile) {
  foreach ($r in @(OtherAppRoots)) {
    try { if ($r.Title -ceq $profile -and (HasText $r.El $T["Profiles.AutoCars"])) { return $r.El } } catch { }
  }
  foreach ($w in @(AppWindows)) {
    try { if ($w.Current.Name -ceq $profile -and (HasText $w $T["Profiles.AutoCars"])) { return $w } } catch { }
  }
  if ($script:mainWin) {
    $w = @($script:mainWin.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty $CT::Window)) |
      Where-Object { $_.Current.Name -ceq $profile }) | Select-Object -First 1
    if ($w -and (HasText $w $T["Profiles.AutoCars"])) { return $w }
  }
  return $null
}
function OpenCars($win, [string]$profile) {
  MenuPress $win "Profiles.Edit"
  $script:cars = $null
  WaitFor { $script:cars = CarsWindow $profile; $null -ne $script:cars } 5000 | Out-Null
  $script:cars
}
function CloseCars([string]$profile) {
  $w = CarsWindow $profile
  if ($w) { $w.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() }
  WaitFor { $null -eq (CarsWindow $profile) } 3000 | Out-Null
}

$prepProfiles = { Write-Profile "Padrão" }
$bodyProfiles = {
  param($win)
  Step "ir para Overlays" (Go $win "Nav.Overlays" $T["Overlays.BackgroundOpacity"])
  Step "seletor '$($T['Profiles.SelectorName'] -f 'Padrão')' na barra de cima" ($null -ne (Selector $win)) "$(@(Matching $win (FormatPattern $T['Profiles.SelectorName'])) -join ' | ')"
  Step "o seletor abre o menu" ($null -ne (OpenMenu $win)) "$(if ($script:menuVia) { "por $script:menuVia" } else { $script:menuNote })"
  if ($script:menuWhere -eq "dentro da janela principal") { Say "  aviso: o menu foi achado dentro da janela principal, não pelo HWND do Popup" }
  RequireMenu | Out-Null
  Step "'$($T['Profiles.Count'] -f 1)' no rodapé" (MenuHas $win ($T["Profiles.Count"] -f 1))
  $del = Button (RequireMenu) "Profiles.Delete"
  Step "o único perfil não pode ser excluído ('$($T['Profiles.Delete'])' apagado)" ($del -and -not $del.Current.IsEnabled)
  ShotMenu $win "um-perfil"

  $p2 = & $newName 2
  MenuPress $win "Profiles.New"
  Step "'$($T['Profiles.New'])': '$p2' criado e ativo" (WaitFor { (ProfilesAre @("Padrão", $p2)) -and (ActiveProfile) -ceq $p2 } 5000) (ProfileList)
  Step "o menu continua aberto, com '$($T['Profiles.Count'] -f 2)'" (WaitFor { MenuHas $win ($T["Profiles.Count"] -f 2) } 3000)

  # Renomear o ativo: o certo, um nome que já existe e um vazio (o campo fica aberto depois de um erro).
  Step "'$($T['Profiles.Rename'])' abre o campo e grava 'GT3 Sprint'" (RenameActive $win "GT3 Sprint") "texto por $script:textVia"
  Step "renomeado para 'GT3 Sprint' e continua ativo" (WaitFor { (ProfilesAre @("Padrão", "GT3 Sprint")) -and (ActiveProfile) -ceq "GT3 Sprint" } 5000) (ProfileList)
  Step "o arquivo antigo some" (-not (Test-Path -LiteralPath (ProfileFile $p2)))
  Step "seletor com o nome novo" (WaitFor { (Selector $win).Current.Name -ceq ($T["Profiles.SelectorName"] -f "GT3 Sprint") } 3000)
  Step "nome repetido: o campo recebe 'Padrão'" (RenameActive $win "Padrão") "texto por $script:textVia"
  Step "nome repetido: '$($T['Profiles.NameTaken'])' no rodapé" (WaitFor { MenuHas $win $T["Profiles.NameTaken"] } 5000)
  Step "nome repetido: nada muda" (ProfilesAre @("Padrão", "GT3 Sprint")) (ProfileList)
  ShotMenu $win "nome-repetido"
  # O campo continua aberto depois do erro: o nome vazio vai no mesmo campo.
  Step "nome vazio: o campo recebe só espaços" (SetMenuText "   ") "texto por $script:textVia"
  Press (MenuButton "Common.Save")
  Step "nome vazio: '$($T['Profiles.InvalidName'] -f 40)'" (WaitFor { MenuHas $win ($T["Profiles.InvalidName"] -f 40) } 5000)
  Step "nome vazio: nada muda" (ProfilesAre @("Padrão", "GT3 Sprint")) (ProfileList)
  Press (MenuButton "Common.Cancel")
  Step "'$($T['Common.Cancel'])' fecha o campo" (WaitFor { $null -eq (MenuEdit) } 3000)

  # Duplicar o ativo (GT3 Sprint), trocar pela lista do menu e excluir a cópia (excluir vale para o ativo).
  $copy = & $copyOf "GT3 Sprint"
  MenuPress $win "Profiles.Duplicate"
  Step "'$($T['Profiles.Duplicate'])': '$copy'" (WaitFor { ProfilesAre @("Padrão", "GT3 Sprint", $copy) } 5000) (ProfileList)
  Step "duplicar não troca o ativo" ((ActiveProfile) -ceq "GT3 Sprint")
  Press (MenuProfile $win "Padrão")
  Step "trocar pela lista do menu: ativo 'Padrão'" (WaitFor { (ActiveProfile) -ceq "Padrão" } 5000)
  Step "trocar fecha o menu" (WaitFor { $null -eq (ProfileMenu) } 3000)
  Press (MenuProfile $win $copy)
  Step "ativo '$copy'" (WaitFor { (ActiveProfile) -ceq $copy } 5000)
  MenuPress $win "Profiles.Delete"
  Step "'$($T['Profiles.Delete'])' pede '$($T['Profiles.ConfirmDelete'])'" (WaitFor { $null -ne (MenuConfirm) } 3000) "menu: $script:menuVia"
  Step "nada excluído antes de confirmar" (ProfilesAre @("Padrão", "GT3 Sprint", $copy))
  ShotMenu $win "confirmar-exclusao"
  # Rodada 4: o menu fechou entre o pedido e a confirmação (fechar desfaz o pedido). Se fechar, é um passo que falha,
  # com o diagnóstico, para a rodada mostrar o caso; depois o roteiro pede de novo, para ainda testar a exclusão.
  if ($null -eq (MenuConfirm)) {
    MenuDiagnostics $win "antes-de-confirmar"
    Step "o menu continuou aberto entre '$($T['Profiles.Delete'])' e '$($T['Profiles.ConfirmDelete'])'" $false "diagnóstico 'antes-de-confirmar' em $($script:caseName)-menu.log; pedindo a exclusão de novo"
    MenuPress $win "Profiles.Delete"
    WaitFor { $null -ne (MenuConfirm) } 3000 | Out-Null
  }
  Press (MenuButton "Profiles.ConfirmDelete")
  Step "excluído '$copy'" (WaitFor { ProfilesAre @("Padrão", "GT3 Sprint") } 5000) (ProfileList)
  Step "outro perfil fica ativo" (@("Padrão", "GT3 Sprint") -ccontains (ActiveProfile)) "ativo: $(ActiveProfile)"

  # Sem limite de perfis (GR-020): cria até o 6º e duplica o 7º, com o menu aberto o tempo todo.
  foreach ($n in 3..6) {
    $pn = & $newName $n
    MenuPress $win "Profiles.New"
    Step "'$pn' criado e ativo" (WaitFor { (@(ProfileNames) -ccontains $pn) -and @(ProfileNames).Count -eq $n -and (ActiveProfile) -ceq $pn } 5000) (ProfileList)
  }
  Step "'$($T['Profiles.Count'] -f 6)'" (WaitFor { MenuHas $win ($T["Profiles.Count"] -f 6) } 3000)
  $p6 = & $newName 6
  MenuPress $win "Profiles.Duplicate"
  Step "'$($T['Profiles.Duplicate'])': 7 perfis" (WaitFor { (@(ProfileNames).Count -eq 7) -and (@(ProfileNames) -ccontains (& $copyOf $p6)) } 5000) (ProfileList)
  Step "'$($T['Profiles.Count'] -f 7)'" (WaitFor { MenuHas $win ($T["Profiles.Count"] -f 7) } 3000)
  Step "nenhuma caixa do Windows" ((DialogState) -eq "fechada")
  ShotMenu $win "sete-perfis"
  CloseMenu $win
  Step "o menu fecha pelo seletor" ($null -eq (ProfileMenu))
}

# O carro do jogador no SdkSimulator (RaceSim.PlayerIdx 7, classe GT3).
$simCar = "Ferrari 296 GT3"
$prepCars = { Write-Profile "Padrão"; Write-Profile "GT3" ('"autoSwitchCars": ["' + $simCar + '"]') }
$connected = { param($win) HasMatch $win (FormatPattern $T["Game.Connected"]) }
$bodyCars = {
  param($win)
  Step "ir para Overlays" (Go $win "Nav.Overlays" $T["Overlays.BackgroundOpacity"])
  Step "ativo 'Padrão' antes do simulador" ((ActiveProfile) -ceq "Padrão")
  Start-Sim
  Step "simulador conectado (status no topo)" (WaitFor { & $connected $win } 20000)
  Step "entrar com o '$simCar' ativa o perfil 'GT3'" (WaitFor { (ActiveProfile) -ceq "GT3" } 15000)
  Step "log: troca de perfil por carro" (AppHas "Troca de perfil por carro: $([regex]::Escape($simCar)) → GT3")
  Step "o seletor acompanha: '$($T['Profiles.SelectorName'] -f 'GT3')'" (WaitFor { (Selector $win).Current.Name -ceq ($T["Profiles.SelectorName"] -f "GT3") } 5000)

  # O GT3 já tem o carro: a janelinha mostra e não oferece "+ Carro atual".
  $cars = OpenCars $win "GT3"
  Step "'$($T['Profiles.Edit'])' abre a janelinha do 'GT3'" ($null -ne $cars)
  if ($cars) {
    Step "'$($T['Profiles.Cars']) $simCar' na janelinha" (HasText $cars "$($T['Profiles.Cars']) $simCar")
    Step "'$($T['Profiles.AddCar'])' não aparece (o carro já é dele)" ($null -eq (Button $cars "Profiles.AddCar"))
    Shot $cars "carro-gt3"
  }
  CloseCars "GT3"

  # Trocar à mão pelo menu: o app não desfaz, mesmo com o carro do GT3 na pista.
  Press (MenuProfile $win "Padrão")
  Step "trocar à mão pelo menu para 'Padrão'" (WaitFor { (ActiveProfile) -ceq "Padrão" } 5000)
  Start-Sleep -Seconds 6
  Step "o app não desfaz a troca à mão (mesmo carro)" ((ActiveProfile) -ceq "Padrão")

  # "+ Carro atual" no Padrão: o carro passa para ele e sai do GT3; "Limpar" tira.
  $cars = OpenCars $win "Padrão"
  Step "'$($T['Profiles.Edit'])' abre a janelinha do 'Padrão'" ($null -ne $cars)
  $add = if ($cars) { Button $cars "Profiles.AddCar" } else { $null }
  Step "'$($T['Profiles.AddCar'])' aparece no 'Padrão'" ($null -ne $add)
  if ($add) { Press $add }
  Step "'$($T['Profiles.AddCar'])' passa o carro para o 'Padrão' e tira do 'GT3'" (WaitFor { (@(CarsOf "Padrão") -contains $simCar) -and @(CarsOf "GT3").Count -eq 0 } 5000)
  Step "a janelinha mostra '$($T['Profiles.Cars']) $simCar'" (WaitFor { $w = CarsWindow "Padrão"; $w -and (HasText $w "$($T['Profiles.Cars']) $simCar") } 3000)
  if ($cars) { Shot $cars "carro-no-padrao" }
  $clear = if ($cars) { Button $cars "Profiles.ClearCars" } else { $null }
  if ($clear) { Press $clear }
  Step "'$($T['Profiles.ClearCars'])' tira o carro do 'Padrão'" (WaitFor { @(CarsOf "Padrão").Count -eq 0 } 5000)
  CloseCars "Padrão"
  Step "a janelinha fecha" ($null -eq (CarsWindow "Padrão"))
}

# --- Atualização ---------------------------------------------------------------------------------------------------
$prepUpdates = { Write-Profile "Padrão" }
$prepBeta = { Write-Profile "Padrão"; Write-Settings (SettingsJson "Padrão" '{ "auto": false }' "Beta") }
function CheckUpdates($win) {
  Step "ir para Sobre" (Go $win "Nav.About" $T["About.Updates"])
  Assert-UpdateSafe "Verificar atualizações"
  Press (Button $win "About.Check")
}
# A linha do log da procura. O UpdateService escreve "Atualizações: {Result} ({Version})", com o Version "-" quando não
# há versão nova. O Serilog põe o enum do {Result} entre aspas (o template não usa ":l" nele), e a versão, que é texto,
# sai sem aspas pelo {Message:lj}: [INF] Atualizações: "Failed" (-), "UpToDate" (-), "Available" (99.0.0),
# "Available" (99.1.0-beta.1) (visto na rodada de 2026-11-15, 120/124, pelo detalhe deste passo). O padrão aceita o
# resultado com ou sem aspas, casa com a linha inteira sem depender do acento ("Atualiza\S*:"), espera até 5 s e, se
# falhar, traz no detalhe as linhas de atualização que o log tem.
function UpdateLogStep([string]$result, [string]$version = "-") {
  $expected = "$result ($version)"
  $pattern = 'Atualiza\S*: "?' + [regex]::Escape($result) + '"? \(' + [regex]::Escape($version) + '\)\s*$'
  $ok = WaitFor { AppHas $pattern } 5000
  $detail = ""
  if (-not $ok) {
    $seen = @(AppLog | Where-Object { $_ -match 'Atualiza' } | ForEach-Object { $_ -replace '^\S+ \S+ ', '' })
    $detail = "no log: " + $(if ($seen.Count -gt 0) { $seen -join ' | ' } else { "nenhuma linha de atualização" })
  }
  Step "log: Atualizações: $expected" $ok $detail
}
function NothingDownloaded {
  $dir = Join-Path $script:data "cache\updates"
  (-not (Test-Path -LiteralPath $dir)) -or @(Get-ChildItem -LiteralPath $dir -File).Count -eq 0
}
function OnlyReleasesAsked {
  $fromApp = @($script:releases.Requests() | Where-Object { $_ -match "PitWallHUD/" })
  $fromApp.Count -ge 1 -and @($fromApp | Where-Object { $_ -notmatch "^GET /releases[ ?]" }).Count -eq 0
}
$bodyUpdateOffline = {
  param($win)
  CheckUpdates $win
  Step "'$($T['About.Update.CheckFailed'])'" (WaitFor { HasText $win $T["About.Update.CheckFailed"] } 35000)
  UpdateLogStep "Failed"
  Step "sem '$($T['About.Update.Download'])'" ($null -eq (Button $win "About.Update.Download"))
  Shot $win "fora-do-ar"
}
$bodyUpdateCurrent = {
  param($win)
  CheckUpdates $win
  Step "'$($T['About.Update.UpToDate'])' (release v$appVersion e v0.0.1)" (WaitFor { HasText $win $T["About.Update.UpToDate"] } 15000)
  UpdateLogStep "UpToDate"
  Step "sem '$($T['About.Update.Download'])'" ($null -eq (Button $win "About.Update.Download"))
  Step "o app só pediu GET /releases" (OnlyReleasesAsked)
  Shot $win "em-dia"
}
$bodyUpdateNew = {
  param($win)
  CheckUpdates $win
  $available = $T["About.Update.Available"] -f "99.0.0"
  Step "'$available' (a beta fica de fora no Estável)" (WaitFor { HasText $win $available } 15000)
  UpdateLogStep "Available" "99.0.0"
  Step "'$($T['About.Update.Download'])' e '$($T['About.Update.Notes'])' aparecem (não são clicados)" ($null -ne (Button $win "About.Update.Download") -and $null -ne (Button $win "About.Update.Notes"))
  Shot $win "versao-nova"
  Start-Sleep -Seconds 3
  Step "nenhum download começou (continua '$available')" (HasText $win $available)
  Step "nada na pasta de atualizações" (NothingDownloaded)
  Step "o app só pediu GET /releases" (OnlyReleasesAsked)
}
$bodyUpdateBeta = {
  param($win)
  CheckUpdates $win
  $available = $T["About.Update.Available"] -f "99.1.0-beta.1"
  Step "canal Beta: '$available'" (WaitFor { HasText $win $available } 15000)
  UpdateLogStep "Available" "99.1.0-beta.1"
  Shot $win "beta"
  Start-Sleep -Seconds 3
  Step "nada na pasta de atualizações" (NothingDownloaded)
  Step "o app só pediu GET /releases" (OnlyReleasesAsked)
}
# Assinatura do instalador (L.30). Os arquivos da pasta de atualizações e os pedidos do app ao servidor do roteiro.
function UpdateFiles {
  $dir = Join-Path $script:data "cache\updates"
  if (-not (Test-Path -LiteralPath $dir)) { return @() }
  # Ordem ordinal: o Sort-Object ignora maiúsculas e poria o pending.json antes do PitWallHUD-Setup (tela da L.30, 25/11).
  $names = [string[]]@(Get-ChildItem -LiteralPath $dir -File | ForEach-Object { $_.Name })
  [Array]::Sort($names, [StringComparer]::Ordinal)
  $names
}
function AppAsked([string]$suffix) {
  @($script:releases.Requests() | Where-Object { $_ -match "PitWallHUD/" -and $_ -match ("^GET /dl/\S+" + [regex]::Escape($suffix) + " ") }).Count
}
# Até "versão 99.0.0 disponível" e o clique em "Baixar e instalar" (PressDownload confere tudo antes).
function CheckAndDownload($win) {
  CheckUpdates $win
  $available = $T["About.Update.Available"] -f "99.0.0"
  Step "'$available'" (WaitFor { HasText $win $available } 15000)
  UpdateLogStep "Available" "99.0.0"
  PressDownload $win
}
function RejectedSteps($win, [string]$result) {
  $rejected = $T["About.Update.Rejected"] -f "99.0.0"
  Step "'$rejected'" (WaitFor { HasText $win $rejected } 20000)
  Step "'$($T['About.Update.RejectedDetail'])'" (HasText $win $T["About.Update.RejectedDetail"])
  Step "'$($T['About.Update.DownloadPage'])' aparece (não é clicado)" ($null -ne (Button $win "About.Update.DownloadPage"))
  Step "sem '$($T['About.Update.Install'])' nem '$($T['About.Update.Download'])'" ($null -eq (Button $win "About.Update.Install") -and $null -eq (Button $win "About.Update.Download"))
  Step "log: Instalador da versão 99.0.0 recusado: $result" (WaitFor { AppHas ('Instalador da vers\S+ "?99\.0\.0"? recusado: "?' + $result + '"?') } 5000)
  Step "nada na pasta de atualizações ($((UpdateFiles) -join ', '))" (@(UpdateFiles).Count -eq 0)
}
$bodyUpdateSigned = {
  param($win)
  CheckAndDownload $win
  $ready = $T["About.Update.Ready"] -f "99.0.0"
  Step "'$ready'" (WaitFor { HasText $win $ready } 20000)
  Step "log: Versão 99.0.0 baixada e conferida" (WaitFor { AppHas 'Vers\S+ "?99\.0\.0"? baixada e conferida' } 5000)
  $files = @(UpdateFiles)
  Step "na pasta de atualizações: o instalador, o .sig e o pending.json ($($files -join ', '))" (($files -join '|') -ceq "PitWallHUD-Setup-99.0.0.exe|PitWallHUD-Setup-99.0.0.exe.sig|pending.json")
  Step "o app baixou o .sig e o instalador do servidor do roteiro" ((AppAsked ".exe.sig") -ge 1 -and (AppAsked ".exe") -ge 1)
  Step "'$($T['About.Update.Install'])' aparece (NÃO é clicado)" ($null -ne (Button $win "About.Update.Install"))
  Step "sem '$($T['About.Update.DownloadPage'])'" ($null -eq (Button $win "About.Update.DownloadPage"))
  Shot $win "assinada-pronta"
}
$bodyUpdateUnsigned = {
  param($win)
  CheckAndDownload $win
  RejectedSteps $win "Unsigned"
  Step "o instalador não foi baixado (nenhum GET do .exe)" ((AppAsked ".exe") -eq 0)
  Shot $win "sem-sig-recusada"
}
$bodyUpdateBadSig = {
  param($win)
  CheckAndDownload $win
  RejectedSteps $win "BadSignature"
  Step "o instalador foi baixado e apagado (1 GET do .exe)" ((AppAsked ".exe") -eq 1)
  Shot $win "sig-errado-recusada"
  # A mesma versão não é baixada de novo nesta sessão.
  Assert-UpdateSafe "Verificar atualizações de novo"
  Press (Button $win "About.Check")
  Start-Sleep -Seconds 3
  Step "'Verificar atualizações' de novo: continua recusada e sem novo download" ((HasText $win ($T["About.Update.Rejected"] -f "99.0.0")) -and (AppAsked ".exe") -eq 1)
}

# --- Arquivos do passo manual de importar (-Case backup-files) -----------------------------------------------------
# Não abre o app, o simulador nem servidor: grava numa pasta temporária nova uma pasta de dados com 4 perfis (data\,
# o mesmo settings.json dos casos) e os .pwhud de teste (arquivos\), com as mesmas funções dos casos de
# importar. A pasta fica (o passo manual usa); apague-a no fim.
function Write-BackupFiles {
  $outDir = Join-Path $env:TEMP ("pitwall-pwhud-" + [Guid]::NewGuid().ToString("N"))
  if (IsRealData $outDir) { throw "a pasta temporária cai na pasta de dados real" }
  $script:tmp = $outDir; $script:data = Join-Path $outDir "data"; $script:work = Join-Path $outDir "arquivos"
  New-Item -ItemType Directory -Force (Join-Path $script:data "profiles"), $script:work | Out-Null
  Write-Settings (SettingsJson)
  foreach ($p in $fourProfiles) { Write-Profile $p }
  New-LayoutFile (Join-Path $script:work "layout.pwhud")
  & $prepBad
  & $prepOld
  Say "Pasta de dados (4 perfis: $($fourProfiles -join ', ')): $script:data"
  Say "  (data\backups tem um backup ilegível, que não pode aparecer em Backups recentes)"
  Say "Arquivos para importar ($script:work):"
  foreach ($file in Get-ChildItem -LiteralPath $script:work -File) { Say "  $($file.Name)" }
  Say "Abra o app com PITWALL_DATA_DIR=$script:data, PITWALL_UPDATE_URL=$($DeadUrl)releases e PITWALL_SDK_SUFFIX=-sim (tools/qa/README.md › Passos manuais); apague $outDir no fim."
  Say "RESULTADO: OK · arquivos gravados em $outDir"
}
if ($Case -eq "backup-files") { Write-BackupFiles; return }

# --- Execução ------------------------------------------------------------------------------------------------------
Say "Backup, perfis e atualização · build Debug v$appVersion · Smart App Control: $sacText · fotos e registros em $S"
Say "Casos: $($todo -join ', ')"
if (@($todo | Where-Object { $experimental -contains $_ }).Count -gt 0) { Say "ATENÇÃO: caso EXPERIMENTAL (o arrasto por roteiro travou neste PC em 2026-11-15; importar é passo manual). Ele move o cursor (arrastar); não mexa no mouse. O arrasto cancela sozinho em 6 s, ou ao mover o mouse." }
foreach ($c in $todo) {
  if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { Say "iRacing aberto: parando antes do caso $c"; $script:results.Add("FALHOU · $c · iRacing aberto: caso não rodado"); break }
  switch ($c) {
    "backup-import" { Run-Case $c @{} $prepImport $bodyImport }
    "backup-bad-files" { Run-Case $c @{} $prepBad $bodyBad }
    "backup-old-version" { Run-Case $c @{} $prepOld $bodyOld }
    "backup-auto" { Run-Case $c @{} $prepAuto $bodyAuto }
    "profiles" { Run-Case $c @{} $prepProfiles $bodyProfiles }
    "car-switch" { Run-Case $c @{} $prepCars $bodyCars }
    "update-offline" { Run-Case $c @{} $prepUpdates $bodyUpdateOffline }
    "update-current" { Run-Case $c @{ Update = "current" } $prepUpdates $bodyUpdateCurrent }
    "update-new" { Run-Case $c @{ Update = "new" } $prepUpdates $bodyUpdateNew }
    "update-beta" { Run-Case $c @{ Update = "beta" } $prepBeta $bodyUpdateBeta }
    "update-signed" { Run-Case $c @{ Update = "signed" } $prepUpdates $bodyUpdateSigned }
    "update-unsigned" { Run-Case $c @{ Update = "unsigned" } $prepUpdates $bodyUpdateUnsigned }
    "update-badsig" { Run-Case $c @{ Update = "badsig" } $prepUpdates $bodyUpdateBadSig }
    default { $script:results.Add("FALHOU · '$c' · caso desconhecido: não rodou"); Say "caso desconhecido: '$c'" }
  }
  # Nada fica aberto entre um caso e outro.
  if (-not (WaitFor { -not (Get-Process -Name "PitWallHUD", "SdkSimulator" -ErrorAction SilentlyContinue) } 10000)) {
    Say "AVISO: ainda há PitWallHUD ou SdkSimulator aberto; parando aqui"
    $script:results.Add("FALHOU · $c · processo ainda aberto; casos seguintes não rodaram"); break
  }
}
$fails = @($script:results | Where-Object { $_ -like "FALHOU*" })
Say ""; Say "=== resumo"
foreach ($line in $script:results) { Say $line }
# Nenhum passo rodado não é sucesso (em 2026-11-15 um erro de nome fez o roteiro da parte 1 pular todos os casos).
$verdict = if ($script:results.Count -eq 0) { "FALHOU (nenhum passo rodou)" } elseif ($fails.Count -eq 0) { "OK" } else { "FALHOU ($($fails.Count))" }
Say ("RESULTADO: {0} · {1} passos · fotos e registros em {2}" -f $verdict, $script:results.Count, $S)
