param([string]$Root = "", [string]$S = (Join-Path $env:TEMP "pitwall-qa-shots"), [string]$Case = "all", [string]$WindowMonitor = "")
# Telas do app na tela (L.6, parte 3; docs/03 §1–§8, docs/09, docs/10), sem o jogo e sem o simulador. Um
# app por caso, cada um numa pasta de dados temporária nova, apagada no fim. -Case (padrão all, todos em sequência;
# pages roda os três idiomas):
#   intro             primeira abertura com a pasta vazia: os 6 passos da introdução, o idioma (Português), o nome, o
#                     cartão do jogo, o pacote (Mínimo no lugar do Essencial marcado), as preferências (sem tocar em
#                     "Iniciar com o Windows") e o "Pronto" com o resumo e a escala ("Tamanho dos overlays: N %",
#                     pela altura lógica do monitor principal; docs/05 §5.23, a regra de 2026-11-27); "Ir para o app" abre a janela
#                     principal. Confere o settings.json, o perfil (Standings, Relative e Radar ligados, o pacote
#                     guardado, a escala), o log e que a chave Run do Windows (iniciar com o Windows) ficou como estava.
#   pages-pt          as 5 páginas do menu (Overlays, Configurações, Backup, Ajuda, Sobre) e as telas de
#   pages-en          configuração de cada overlay ("Configurar →"), em português, inglês ou espanhol (o idioma vai no
#   pages-es          settings.json): cada uma abre, ganha uma foto e não cita "iRacing", fora a Ajuda (as perguntas do
#                     jogo, com o filtro "iRacing") e o aviso de marcas do Sobre (About.Brands.2). Em cada tela de
#                     configuração (L.22, docs/03 §9): o trilho de seções com "Quando aparece" e "Aparência" e sem
#                     "Abrir tudo"; abre a seção "Quando aparece" pelo trilho (Select) e fotografa as três caixas
#                     Treino · Quali · Corrida, todas marcadas (L.19); no Radar, ali mesmo, o passo 2 (Aparecer) com as
#                     três escolhas e a caixa Resultado; no Standings, desmarca Treino e Quali, confere que Corrida
#                     fica sozinha, apagada, que não desmarca e que o perfil grava "Race", e marca as três de novo.
#                     Só caixas (Toggle) e itens do trilho (Select): nenhum botão. No fim, o log sem [ERR] nem [FTL].
#                     Tudo grátis (GR-020.1): nenhuma página nem tela de configuração fala em apoiador
#                     (SupporterMentions: "apoiador", "supporter", "apoyo", "extras de", "Tudo grátis"…); a tela Overlays
#                     sem selo de extras; o Sobre com "Código-fonte" e "Apoiar no Ko-fi" (que não são clicados: abririam o
#                     navegador). Sem licença e sem servidor (GR-020.2): o menu sem a Ativação; a Ajuda com "Reportar um
#                     problema" e "Sugerir um recurso" (não clicados: abrem a issue no GitHub, no navegador), o texto que
#                     cita o GitHub e nenhum campo de texto além da busca (o formulário de feedback saiu).
#   edit-background   modo edição pelo botão da janela principal; um clique num overlay o seleciona (etiqueta "x … · y …")
#                     e um clique no fundo do modo edição, longe dos overlays e da faixa, tira a seleção, mantém o modo
#                     edição e deixa os overlays por cima do fundo (OverlayManager.EnsureBackdrop; docs/03 §8, decisão
#                     de 2026-11-15). Sai pelo "Concluir" da faixa. USA O MOUSE: dois cliques.
# Travas: aborta com o iRacing, o PitWall HUD, o SdkSimulator ou o FakeUpdateServer abertos, no começo e antes de cada
# caso; recusa a pasta de dados real em qualquer parâmetro e num PITWALL_DATA_DIR do terminal; só o build Debug;
# PITWALL_SDK_SUFFIX=-sim; PITWALL_UPDATE_URL na porta 1. Conferidos no ambiente do processo do app antes de abrir
# (Assert-AppEnv), com a porta 1 fechada. O roteiro só clica numa lista fechada de botões (lista branca no PressKey):
# nada de "Gerar relatório", "Reportar um problema", "Sugerir um recurso", "Comunidade", Ko-fi, Código-fonte, links ou
# pastas.
# Nenhuma foto com uma caixa #32770 do app aberta (achada pelo Win32 e pelo UI Automation).
# UI Automation (Invoke, Select, Toggle e Value), sem mouse nem teclado, fora o edit-background: ali o cursor vai até o
# ponto e o C# do roteiro (Q66Win.ClickAt), sem o PowerShell no meio, confere que o cursor está no ponto e que o ponto
# é da janela certa do app (Win32 WindowFromPoint) e aperta e solta o botão esquerdo nesse ponto (SendInput absoluto);
# depois o cursor volta. Se o cursor sair do ponto (alguém mexeu no mouse), o clique não conta e o roteiro não clica
# mais nesta rodada. Se o iRacing abrir no meio de um caso, o caso para (conferido a cada espera).
# Fotos do modo edição: só a área em volta das janelas do app no monitor (o véu do modo edição é transparente, e o que
# estiver atrás dele, perto dos overlays, aparece na foto).
# Fotos e as linhas do log do app vão para $S (telas-<caso>-*); no fim, um PASSOU ou FALHOU por passo e o RESULTADO
# (FALHOU sem nenhum passo).
# -WindowMonitor 1920x1080 ou -WindowMonitor 3 (L.34, escala do Windows acima de 100 %): a janela do app abre nessa tela. O WPF abre a
# janela na tela do mouse (CenterScreen), e o roteiro leva o cursor ao meio da área útil dela antes de abrir o app, sem
# clicar, e o devolve quando a janela aparece. Confere que a janela inteira (a moldura visível, DWM) cabe na área útil
# dessa tela e registra a escala de cada tela e o tamanho lógico da janela. Pensado para o -Case pages.
# Rodar: powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\app-screens.ps1 [-Case intro] [-S <pasta das fotos>] [-WindowMonitor 1920x1080]
# A versão atual do perfil (Profile.CurrentSchemaVersion; o OverlayPacksTests confere): numa versão antiga, a migração
# mudaria os padrões de fábrica (a v4 liga a conta do Combustível).
$profileSchema = 5
if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
# Aborto antes de qualquer caso: o motivo e um RESULTADO de FALHOU, para quem lê só o fim do log (run-all).
function PreAbort([string]$why) { $why; "RESULTADO: FALHOU (pré-checagem: $why)" }
$groups = [ordered]@{ pages = @("pages-pt", "pages-en", "pages-es") }
$allCases = @("intro", "pages-pt", "pages-en", "pages-es", "edit-background")
$todo = @(if ($Case -eq "all") { $allCases } elseif ($groups.Contains($Case)) { $groups[$Case] } elseif ($allCases -contains $Case) { $Case })
if ($todo.Count -eq 0) { PreAbort "caso desconhecido: $Case (use all, pages ou um destes: $($allCases -join ', '))"; return }
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { PreAbort "iRacing aberto: abortado"; return }
foreach ($proc in @("PitWallHUD", "SdkSimulator", "FakeUpdateServer")) {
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
if ($env:PITWALL_UPDATE_URL -and $env:PITWALL_UPDATE_URL -cne ($DeadUrl + "releases")) { PreAbort "PITWALL_UPDATE_URL fora do permitido neste terminal ($env:PITWALL_UPDATE_URL): abortado"; return }

# Só o build Debug (o mesmo das partes 1 e 2).
$appExe = Join-Path $Root "src\PitWall.App\bin\Debug\net10.0-windows\PitWallHUD.exe"
if (-not (Test-Path -LiteralPath $appExe -PathType Leaf)) { PreAbort "falta $appExe (rode dotnet build PitWallHUD.sln, em Debug): abortado"; return }

function PortOpen([int]$port) {
  $client = New-Object Net.Sockets.TcpClient
  try { $client.Connect("127.0.0.1", $port); return $true } catch { return $false } finally { $client.Close() }
}
if (PortOpen 1) { PreAbort "a porta 1 respondeu: o servidor 'fora do ar' não vale: abortado"; return }

$sac = (Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy" -ErrorAction SilentlyContinue).VerifiedAndReputablePolicyState
$sacText = switch ($sac) { 0 { "desligado" } 1 { "LIGADO (DLL recém-compilada pode ser barrada)" } 2 { "avaliação" } default { "desconhecido" } }

# --- Textos da interface: o .resx neutro (pt-BR) e, por cima, o do idioma ------------------------------------------
$locDir = Join-Path $Root "src\PitWall.UI\Localization"
function Load-Texts([string]$file) {
  $table = @{}
  foreach ($name in @("Strings.resx", $file)) {
    if (-not $name) { continue }
    [xml]$doc = [IO.File]::ReadAllText((Join-Path $locDir $name), [Text.Encoding]::UTF8)
    foreach ($d in $doc.root.data) { $table[[string]$d.name] = [string]$d.value }
  }
  $table
}
$TL = @{ pt = (Load-Texts ""); en = (Load-Texts "Strings.en.resx"); es = (Load-Texts "Strings.es.resx") }
$T = $TL["pt"]
$needed = @("App.Name", "Nav.Overlays", "Nav.Settings", "Nav.Backup", "Nav.Help", "Nav.About",
  "Head.EditMode", "Game.Waiting", "Edit.Coords", "Edit.Done", "Overlays.BackgroundOpacity", "Settings.Appearance",
  "Bkp.Recent", "Help.Faq", "Help.Faq.All", "Help.Faq.iracing", "Help.Faq.iracing.Desc", "Help.Faq.general.Desc", "About.Updates", "About.Brands.2", "Overlays.Configure", "Cfg.Preview",
  "Help.ReportProblem", "Help.Suggest", "Help.MoreHelpDesc", "Help.SearchLabel", "About.Kofi", "About.Source", "Common.Cancel", "Lang.Portuguese", "Onb.Skip", "Onb.Begin",
  "Onb.Continue", "Onb.Finish", "Onb.GoApp", "Onb.WelcomeTitle", "Onb.NameTitle", "Onb.NameLabel", "Onb.GameTitle",
  "Onb.OvTitle", "Onb.PrefTitle", "Onb.Pack.Minimal", "Onb.Pack.Essential", "Onb.Summary", "Onb.DoneTitleName",
  "Onb.Scale", "Onb.ScaleValue", "Settings.StartWithWindows", "Std.Cfg.TabLook", "Std.Cfg.TabClasses", "When.Title", "When.Result",
  "Screen.Group", "Screen.Now", "Screen.Numbering", "Onb.ScreenQuestion", "Cfg.ShowIn", "ShowIn.Practice",
  "ShowIn.Qualify", "ShowIn.Race", "Rad.Cfg.Appear", "Rad.Cfg.Appear.Always", "Rad.Cfg.Appear.CarsNearby", "Rad.Cfg.Appear.CarsApproaching",
  "Cfg.PreviewSession", "Cfg.PreviewReal", "Rad.Seq.Shows", "Rad.Seq.Hides")
foreach ($lang in @("pt", "en", "es")) {
  $missing = @($needed | Where-Object { -not $TL[$lang].ContainsKey($_) })
  if ($missing.Count -gt 0) { PreAbort "textos não encontrados ($lang): $($missing -join ', '): abortado"; return }
}

New-Item -ItemType Directory -Force $S | Out-Null
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, WindowsBase, UIAutomationClient, UIAutomationTypes, System.IO.Compression, System.IO.Compression.FileSystem
$q66 = @'
using System; using System.Collections.Generic; using System.IO; using System.IO.Compression;
using System.Runtime.InteropServices; using System.Text;

// Lê um .zip pelo diretório central, sem o ZipArchive do .NET Framework: o do PowerShell 5.1 não aceita "<" e ">" num
// nome (o diagnóstico do app trazia "profiles/Perfil do <nome>.json", o marcador do filtro de dados pessoais; hoje é
// "Perfil do _nome_.json") e abre esse .zip sem erro e com 0 entradas (rodada de 2026-11-15). O leitor próprio fica:
// um nome inválido volta a aparecer aqui e no passo "nomes válidos no Windows", e não como lista vazia. Só "stored" (0)
// e "deflate" (8), sem zip64; o resto lança.
// Devolve nome e texto (UTF-8) de cada arquivo.
public static class Q66Zip {
 static int U16(byte[] b, long at) { return BitConverter.ToUInt16(b, (int)at); }
 static long U32(byte[] b, long at) { return BitConverter.ToUInt32(b, (int)at); }
 public static KeyValuePair<string, string>[] Read(string path) {
  byte[] b = File.ReadAllBytes(path);
  long eocd = -1;
  for (long i = b.Length - 22; i >= 0 && i >= b.Length - 22 - 65535; i--) {
   if (b[i] == 0x50 && b[i + 1] == 0x4B && b[i + 2] == 5 && b[i + 3] == 6) { eocd = i; break; } }
  if (eocd < 0) throw new InvalidDataException("sem o fim do diretório central");
  int count = U16(b, eocd + 10);
  long p = U32(b, eocd + 16);
  var list = new List<KeyValuePair<string, string>>();
  for (int k = 0; k < count; k++) {
   if (p + 46 > b.Length || U32(b, p) != 0x02014b50) throw new InvalidDataException("cabeçalho central inválido na entrada " + k);
   int method = U16(b, p + 10);
   long comp = U32(b, p + 20);
   int nameLen = U16(b, p + 28), extraLen = U16(b, p + 30), commentLen = U16(b, p + 32);
   long local = U32(b, p + 42);
   if (comp == 0xFFFFFFFFL || local == 0xFFFFFFFFL) throw new InvalidDataException("zip64 não suportado");
   string name = Encoding.UTF8.GetString(b, (int)p + 46, nameLen);
   if (local + 30 > b.Length || U32(b, local) != 0x04034b50) throw new InvalidDataException("cabeçalho local inválido: " + name);
   long data = local + 30 + U16(b, local + 26) + U16(b, local + 28);
   if (data + comp > b.Length) throw new InvalidDataException("dados fora do arquivo: " + name);
   byte[] raw = new byte[comp];
   Array.Copy(b, data, raw, 0, comp);
   byte[] content;
   if (method == 0) content = raw;
   else if (method == 8) {
    using (var input = new MemoryStream(raw))
    using (var inflate = new DeflateStream(input, CompressionMode.Decompress))
    using (var output = new MemoryStream()) { inflate.CopyTo(output); content = output.ToArray(); } }
   else throw new InvalidDataException("método de compressão " + method + ": " + name);
   list.Add(new KeyValuePair<string, string>(name, Encoding.UTF8.GetString(content)));
   p += 46 + nameLen + extraLen + commentLen; }
  return list.ToArray(); } }

public static class Q66Win {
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
 [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
 [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
 [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT p, uint flags);
 [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
 // A moldura visível da janela (DWMWA_EXTENDED_FRAME_BOUNDS), sem a borda invisível de redimensionar.
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
 public static RECT Frame(IntPtr h) {
  RECT r;
  if (DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0) GetWindowRect(h, out r);
  return r; }
 // Janelas de primeiro nível do processo (inclui as que têm dono, como as caixas do Windows).
 public static IntPtr[] TopWindows(uint pid) {
  var list = new List<IntPtr>();
  EnumWindows(delegate (IntPtr h, IntPtr l) { uint p; GetWindowThreadProcessId(h, out p); if (p == pid) list.Add(h); return true; }, IntPtr.Zero);
  return list.ToArray(); }
 public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, s.Capacity); return s.ToString(); }
 public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, s.Capacity); return s.ToString(); }
 // A janela de primeiro nível no ponto da tela (GA_ROOT) e o processo dono dela.
 public static IntPtr RootAt(int x, int y) { POINT p; p.X = x; p.Y = y; return GetAncestor(WindowFromPoint(p), 2); }
 public static uint PidAt(int x, int y) { uint pid; GetWindowThreadProcessId(RootAt(x, y), out pid); return pid; }
 // Escala do Windows (1,0 = 100 %) do monitor de um ponto.
 public static double ZoomAt(int x, int y) {
  POINT p; p.X = x; p.Y = y; uint dx = 96, dy = 96;
  GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out dx, out dy); return dx / 96.0; }
 [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
 [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
 [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
 [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public MOUSEINPUT mi; }
 const uint MOVE = 0x0001, LEFTDOWN = 0x0002, LEFTUP = 0x0004, VIRTUALDESK = 0x4000, ABSOLUTE = 0x8000;
 static bool Near(int x, int y) { POINT c; GetCursorPos(out c); return Math.Abs(c.X - x) <= 2 && Math.Abs(c.Y - y) <= 2; }
 // Um evento do mouse no ponto (x, y) da tela virtual, em coordenadas absolutas (0..65535): o botão desce e sobe ali,
 // não onde o cursor estiver.
 static bool Send(int x, int y, uint button) {
  int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
  if (vw < 2 || vh < 2) return false;
  INPUT[] input = new INPUT[1];
  input[0].type = 0;  // INPUT_MOUSE
  input[0].mi.dx = (int)Math.Round((x - vx) * 65535.0 / (vw - 1));
  input[0].mi.dy = (int)Math.Round((y - vy) * 65535.0 / (vh - 1));
  input[0].mi.dwFlags = MOVE | ABSOLUTE | VIRTUALDESK | button;
  return SendInput(1, input, Marshal.SizeOf(typeof(INPUT))) == 1; }
 // Um clique conferido, sem o PowerShell no meio: o cursor tem de estar no ponto (±2 px) e a janela de primeiro nível
 // do ponto tem de ser a esperada, do processo pid; logo em seguida o botão desce ali (um SendInput absoluto), 70 ms
 // depois o cursor é conferido de novo e o botão sobe no mesmo ponto (sempre). Devolve "ok", "cursor-fora" (o cursor
 // não estava no ponto: alguém mexeu no mouse), "janela" (a janela do ponto não é a esperada), "mexeu" (o cursor saiu
 // do ponto com o botão apertado) ou "sendinput" (o Windows recusou o evento).
 public static string ClickAt(int x, int y, IntPtr expect, uint pid) {
  if (!Near(x, y)) return "cursor-fora";
  if (RootAt(x, y) != expect || PidAt(x, y) != pid) return "janela";
  if (!Send(x, y, LEFTDOWN)) return "sendinput";
  System.Threading.Thread.Sleep(70);
  bool stayed = Near(x, y);
  Send(x, y, LEFTUP);
  return stayed ? "ok" : "mexeu"; }
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; } }
'@
Add-Type -TypeDefinition $q66
[Q66Win]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
# As telas na numeração do app (a principal é a 1, as outras pela borda esquerda e pela de cima), em pixels físicos, com
# a escala de cada uma; o -WindowMonitor escolhe a tela em que a janela abre.
$screens = @([System.Windows.Forms.Screen]::AllScreens | Sort-Object @{ Expression = { -not $_.Primary } }, @{ Expression = { $_.Bounds.X } }, @{ Expression = { $_.Bounds.Y } })
function ScreenZoom($screen) { [Q66Win]::ZoomAt($screen.Bounds.X + 1, $screen.Bounds.Y + 1) }
$screensText = (1..$screens.Count | ForEach-Object { $sc = $screens[$_ - 1]; "$_ = $($sc.Bounds.Width)x$($sc.Bounds.Height) em ($($sc.Bounds.X),$($sc.Bounds.Y)) a $([int][Math]::Round((ScreenZoom $sc) * 100))%$(if ($sc.Primary) { ' principal' })" }) -join "; "
$script:windowScreen = $null
if ($WindowMonitor) {
  if ($WindowMonitor -match '^\d+$') {
    $index = [int]$WindowMonitor
    if ($index -ge 1 -and $index -le $screens.Count) { $script:windowScreen = $screens[$index - 1] }
  } elseif ($WindowMonitor -match '^(\d+)[xX×](\d+)$') {
    $mw = [int]$Matches[1]; $mh = [int]$Matches[2]
    $found = @($screens | Where-Object { $_.Bounds.Width -eq $mw -and $_.Bounds.Height -eq $mh })
    if ($found.Count -eq 1) { $script:windowScreen = $found[0] }
  }
  if (-not $script:windowScreen) { PreAbort "-WindowMonitor ${WindowMonitor}: tela não encontrada (telas: $screensText; use o número ou um tamanho que só uma tenha)"; return }
}
$script:cursorBefore = $null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]; $Walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
$utf8 = New-Object System.Text.UTF8Encoding($false)
$overlayIds = @("standings", "relative", "inputs", "fuel", "session", "delta", "radar", "map", "sectors")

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
function AppErrors { @(AppLog | Where-Object { $_ -match "\[ERR\]|\[FTL\]" }) }
function ReadJson([string]$path) {
  try { return ([IO.File]::ReadAllText($path, [Text.Encoding]::UTF8) | ConvertFrom-Json) } catch { return $null }
}

# --- Arquivos de teste (só na pasta temporária do caso) --------------------------------------------------------------
# Atualização automática DESLIGADA, sem lembrete de apoio, fechar pelo X sai do app, janela grande.
function SettingsJson([string]$language, [string]$userName = "", [string]$active = "Padrão") {
  '{ "schemaVersion": 2, "onboardingDone": true, "userName": "' + $userName + '", "language": "' + $language + '", "windowSize": "Largest", "activeProfile": "' + $active + '", "startup": { "startWithWindows": false, "startMinimized": false, "closeToTray": false }, "updates": { "auto": false, "channel": "Stable" }, "notifications": { "updates": false, "supportReminder": false, "backupCreated": false }, "backup": { "auto": false } }'
}
function ProfileJson([string[]]$enabled, [string]$name = "Padrão") {
  $ov = ($overlayIds | ForEach-Object { $on = if ($enabled -contains $_) { "true" } else { "false" }; """$_"": { ""enabled"": $on, ""showIn"": ""Practice, Qualify, Race"", ""scale"": 1.0, ""opacityOverride"": null, ""placement"": null }" }) -join ", "
  '{ "schemaVersion": ' + $profileSchema + ', "name": "' + $name + '", "overlays": { ' + $ov + ' }, "radar": { "appear": "Always" } }'
}

# O ambiente do app: pasta temporária, atualizações na porta 1, memória do simulador. Conferido antes de abrir o app.
function Assert-AppEnv([string]$what) {
  $envs = $script:psi.EnvironmentVariables
  if ($envs["PITWALL_DATA_DIR"] -cne $script:data -or (IsRealData $envs["PITWALL_DATA_DIR"])) { throw "ABORTADO antes de '$what': PITWALL_DATA_DIR do app é '$($envs["PITWALL_DATA_DIR"])'" }
  if ($envs["PITWALL_UPDATE_URL"] -cne ($DeadUrl + "releases")) { throw "ABORTADO antes de '$what': PITWALL_UPDATE_URL do app é '$($envs["PITWALL_UPDATE_URL"])'" }
  if ($envs["PITWALL_SDK_SUFFIX"] -cne "-sim") { throw "ABORTADO antes de '$what': PITWALL_SDK_SUFFIX do app é '$($envs["PITWALL_SDK_SUFFIX"])'" }
  if (PortOpen 1) { throw "ABORTADO antes de '$what': a porta 1 respondeu" }
  if ($script:app -and $script:app.HasExited) { throw "o app fechou antes de '$what'" }
}
# --- UI Automation -------------------------------------------------------------------------------------------------
# A cada volta da espera, o iRacing: se ele abrir no meio de um caso, o caso para (throw, pego pelo Run-Case). A espera
# entre um caso e outro usa -NoGameCheck: ali quem confere é o laço dos casos, sem perder o resumo.
function WaitFor([scriptblock]$Until, [int]$TimeoutMs = 10000, [switch]$NoGameCheck) {
  $sw = [Diagnostics.Stopwatch]::StartNew()
  do {
    if (-not $NoGameCheck -and (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue)) { throw "iRacing aberto no meio do caso: parado" }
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
# Os nomes visíveis que casam com o padrão (regex).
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
    $b = Ancestor $el $CT::Button 3
    if (-not $b) { continue }
    $id = [string]::Join(",", $b.GetRuntimeId())
    if (-not $seen.ContainsKey($id)) { $seen[$id] = $true; $b }
  }
}
function Button($win, [string]$key) { @(ButtonsNamed $win $T[$key]) | Select-Object -First 1 }
# Lista branca: o roteiro só aperta estes botões (pela chave do .resx). Nada de relatório, issues no GitHub, Comunidade,
# Ko-fi, Código-fonte, links, pastas, Exportar ou Verificar atualizações.
$allowedKeys = @("Onb.Begin", "Onb.Continue", "Onb.Finish", "Onb.GoApp", "Overlays.Configure", "Nav.Overlays",
  "Head.EditMode", "Edit.Done")
function PressEl($el, [string]$key) {
  if ($allowedKeys -cnotcontains $key) { throw "ABORTADO: o roteiro não aperta '$key'" }
  if (-not $el) { throw "botão '$($T[$key])' não encontrado" }
  $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function PressKey($win, [string]$key) { PressEl (Button $win $key) $key }
function SetText($el, [string]$text) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text) }
function Field($win, [string]$key) { @(Named $win $T[$key] $CT::Edit) | Select-Object -First 1 }
function ToggleOn($el) { [string]$el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq "On" }
function CheckFor($win, [string]$key) {
  foreach ($el in @(Named $win $T[$key])) { $c = Ancestor $el $CT::CheckBox 4; if ($c) { return $c } }
  return $null
}
function SetToggle($el, [bool]$on) {
  $tp = $el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
  if (([string]$tp.Current.ToggleState -eq "On") -ne $on) { $tp.Toggle() }
}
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
function RadioSelected($win, [string]$text) {
  $r = RadioFor $win $text
  if (-not $r) { return $false }
  [bool]$r.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected
}
function AppWindows { $AE::RootElement.FindAll($TS::Children, (Cond $AE::ProcessIdProperty $script:app.Id)) }
# A janela principal: o título do app e o menu lateral (a introdução tem o mesmo título e não tem o menu).
function MainWindow([int]$TimeoutMs = 30000) {
  $script:mainWin = $null
  WaitFor { $script:mainWin = AppWindows | Where-Object { $_.Current.Name -eq $T["App.Name"] -and $null -ne (RadioFor $_ $T["Nav.About"]) } | Select-Object -First 1; $null -ne $script:mainWin } $TimeoutMs | Out-Null
  $script:mainWin
}
# Menu lateral: o texto do item fica dentro de um RadioButton; Select() é o clique.
function Go($win, [string]$navKey, [string]$readyText) {
  $radio = RadioFor $win $T[$navKey]
  if (-not $radio) { return $false }
  $radio.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
  return (WaitFor { HasText $win $readyText } 8000)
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
# "iRacing" visível na janela (nomes de texto, botões, campos).
function GameMentions($win) { @(Matching $win 'iRacing') }
# GR-020.1: o conceito de apoiador nos três idiomas (o "Apoiar no Ko-fi" do Sobre não casa: "apoiar", "Support on",
# "Apoyar"), e os textos de antes ("Tudo grátis", "N extras de apoiador").
function SupporterMentions($win) { @(Matching $win '(?i)apoiador|supporter|apoyo\b|extras de|tudo grátis|todo gratis|all free') }

# --- Caixas do Windows (#32770): o roteiro não abre nenhuma; se uma aparecer, nada de foto e ela é fechada ---------------
function DialogHandles {
  if (-not $script:app -or $script:app.HasExited) { return @() }
  @([Q66Win]::TopWindows([uint32]$script:app.Id) | Where-Object { [Q66Win]::IsWindowVisible($_) -and [Q66Win]::ClassOf($_) -eq "#32770" })
}
function UiaDialog {
  if (-not $script:app -or $script:app.HasExited) { return $null }
  $d = AppWindows | Where-Object { $_.Current.ClassName -eq "#32770" } | Select-Object -First 1
  if ($d) { return $d }
  if ($script:mainWin) {
    $d = @($script:mainWin.FindAll($TS::Descendants, (Cond $AE::ClassNameProperty "#32770"))) | Select-Object -First 1
    if ($d) { return $d }
  }
  return $null
}
# O HWND de um elemento, ou IntPtr.Zero quando ele não tem (ou o UI Automation não responde).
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
function CloseDialog {
  $handles = @(DialogHandles)
  $hu = Hwnd (UiaDialog)
  if ($hu -ne [IntPtr]::Zero) { $handles += $hu }
  foreach ($h in $handles) {
    if (-not $h) { continue }
    Say "  caixa do Windows aberta: título '$([Q66Win]::TitleOf([IntPtr]$h))'; fechando (WM_CLOSE)"
    [Q66Win]::PostMessage([IntPtr]$h, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
  }
  WaitFor { (DialogState) -eq "fechada" } 5000 | Out-Null
}

# --- Fotos ---------------------------------------------------------------------------------------------------------
$script:shotN = 0
function ShotFile([string]$slug) { Join-Path $S ("telas-{0}-{1:00}-{2}.png" -f $script:caseName, $script:shotN, $slug) }
function Capture([int]$x, [int]$y, [int]$w, [int]$h, [string]$file) {
  if ($w -le 0 -or $h -le 0) { Say "foto pulada (recorte vazio): $file"; return }
  $bmp = New-Object System.Drawing.Bitmap $w, $h; $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen($x, $y, 0, 0, $bmp.Size); $bmp.Save($file); $g.Dispose(); $bmp.Dispose()
  Say "foto: $file"
}
# A janela por cima das outras durante a foto (e de volta ao normal depois); com rolagem, uma em cima (-a) e outra
# embaixo (-b).
function Shot($win, [string]$slug) {
  $state = DialogState
  if ($state -ne "fechada") { Say "foto pulada (caixa do Windows: $state): $slug"; return }
  $script:shotN++
  $h = Hwnd $win
  if ($h -eq [IntPtr]::Zero) { Say "foto pulada (janela sem HWND): $slug"; return }
  [Q66Win]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x13) | Out-Null  # HWND_TOPMOST, sem mover, sem ativar
  try {
    $scroll = Scroller $win
    $scrolls = $scroll -and $scroll.Current.VerticallyScrollable
    $parts = if ($scrolls) { @("-a", "-b") } else { @("") }
    foreach ($part in $parts) {
      if ($scrolls) { $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, $(if ($part -eq "-a") { 0 } else { 100 })) }
      Start-Sleep -Milliseconds 500
      $state = DialogState
      if ($state -ne "fechada") { Say "foto pulada (caixa do Windows: $state): $slug$part"; continue }
      $r = New-Object Q66Win+RECT; [Q66Win]::GetWindowRect($h, [ref]$r) | Out-Null
      Capture $r.L $r.T ($r.R - $r.L) ($r.B - $r.T) ((ShotFile $slug) -replace '\.png$', "$part.png")
    }
    if ($scrolls) { $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, 0) }
  }
  finally { [Q66Win]::SetWindowPos($h, [IntPtr](-2), 0, 0, 0, 0, 0x13) | Out-Null }  # HWND_NOTOPMOST
}
# No modo edição: só a área das janelas do app (os overlays e os fantasmas, fora o fundo) no monitor dado, com 40 px de
# folga, e não o monitor inteiro (o véu do fundo é transparente: o que está atrás aparece). Sem janela no monitor, nada.
function ShotAppArea($monitor, [string]$slug) {
  $state = DialogState
  if ($state -ne "fechada") { Say "foto pulada (caixa do Windows: $state): $slug"; return }
  $backs = @(Backdrops)
  $left = [int]::MaxValue; $top = [int]::MaxValue; $right = [int]::MinValue; $bottom = [int]::MinValue
  foreach ($h in @(VisibleTop | Where-Object { $backs -notcontains $_ })) {
    $r = RectOf $h
    if ($r.R -le $monitor.X -or $r.L -ge $monitor.Right -or $r.B -le $monitor.Y -or $r.T -ge $monitor.Bottom) { continue }
    $left = [Math]::Min($left, $r.L); $top = [Math]::Min($top, $r.T); $right = [Math]::Max($right, $r.R); $bottom = [Math]::Max($bottom, $r.B)
  }
  if ($left -gt $right) { Say "foto pulada (nenhuma janela do app no monitor): $slug"; return }
  $left = [Math]::Max($monitor.X, $left - 40); $top = [Math]::Max($monitor.Y, $top - 40)
  $right = [Math]::Min($monitor.Right, $right + 40); $bottom = [Math]::Min($monitor.Bottom, $bottom + 40)
  $script:shotN++
  Capture $left $top ($right - $left) ($bottom - $top) (ShotFile $slug)
}

# --- Um caso: pasta nova, app, passos, registro e limpeza ----------------------------------------------------------
# $opt: Fresh (pasta vazia: primeira abertura), Language ("Portuguese", "English", "Spanish"), Lang ("pt", "en", "es"),
# Overlays (os ligados no perfil), UserName (o nome da introdução) e ProfileName (o perfil ativo).
function Run-Case([string]$name, [hashtable]$opt, [scriptblock]$body) {
  $script:caseName = $name; $script:shotN = 0; $script:app = $null; $script:psi = $null; $script:mainWin = $null
  $lang = if ($opt["Lang"]) { [string]$opt["Lang"] } else { "pt" }
  $script:T = $TL[$lang]
  $script:tmp = Join-Path $env:TEMP ("pitwall-telas-" + [Guid]::NewGuid().ToString("N"))
  $script:data = Join-Path $script:tmp "data"; $script:work = Join-Path $script:tmp "work"
  Say ""; Say "=== $name · idioma $lang · pasta $script:tmp"
  try {
    # De novo antes de cada app: o jogo pode ter sido aberto durante os casos anteriores.
    if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { throw "iRacing aberto: abortado antes de abrir o app" }
    foreach ($proc in @("PitWallHUD", "SdkSimulator", "FakeUpdateServer")) { if (Get-Process -Name $proc -ErrorAction SilentlyContinue) { throw "$proc aberto: abortado antes de abrir o app" } }
    if ((IsRealData $script:tmp) -or (IsRealData $script:data)) { throw "a pasta temporária cai na pasta de dados real" }
    New-Item -ItemType Directory -Force $script:data, $script:work | Out-Null
    if (-not $opt["Fresh"]) {
      $profileName = if ($opt["ProfileName"]) { [string]$opt["ProfileName"] } else { "Padrão" }
      New-Item -ItemType Directory -Force (Join-Path $script:data "profiles") | Out-Null
      [IO.File]::WriteAllText((Join-Path $script:data "settings.json"), (SettingsJson ([string]$opt["Language"]) ([string]$opt["UserName"]) $profileName), $utf8)
      [IO.File]::WriteAllText((Join-Path $script:data "profiles\$profileName.json"), (ProfileJson ([string[]]@($opt["Overlays"])) $profileName), $utf8)
    }

    $psi = New-Object System.Diagnostics.ProcessStartInfo $appExe
    $psi.UseShellExecute = $false; $psi.WorkingDirectory = Split-Path -Parent $appExe
    $psi.EnvironmentVariables["PITWALL_DATA_DIR"] = $script:data
    $psi.EnvironmentVariables["PITWALL_UPDATE_URL"] = $DeadUrl + "releases"
    $psi.EnvironmentVariables["PITWALL_SDK_SUFFIX"] = "-sim"
    $script:psi = $psi
    # A chave Run do Windows (iniciar com o Windows) antes de abrir o app: o intro e os pages-* comparam no fim.
    $script:runBefore = RunValue
    Assert-AppEnv "abrir o app"
    if ($script:windowScreen) {
      # -WindowMonitor: o cursor no meio da área útil da tela escolhida (sem clique), para o CenterScreen abrir a janela lá.
      $before = New-Object Q66Win+POINT
      [Q66Win]::GetCursorPos([ref]$before) | Out-Null
      $script:cursorBefore = $before
      $wa = $script:windowScreen.WorkingArea
      [Q66Win]::SetCursorPos([int]($wa.X + $wa.Width / 2), [int]($wa.Y + $wa.Height / 2)) | Out-Null
    }
    $script:app = [Diagnostics.Process]::Start($psi)
    & $body
    if ((DialogState) -ne "fechada") { CloseDialog; Step "nenhuma caixa do Windows aberta no fim" $false }
  }
  catch { Step "roteiro interrompido" $false $_.Exception.Message }
  finally {
    RestoreCursor
    if ($script:app -and -not $script:app.HasExited) { $script:app.Kill(); $script:app.WaitForExit(5000) | Out-Null }
    $appLines = [string[]]@(AppLog | Where-Object { $_ -match "Perfil|edição|\[ERR\]|\[WRN\]|\[FTL\]" })
    Say "--- app:"
    foreach ($line in $appLines) { Say "app: $($line -replace '^\S+ ', '')" }
    [IO.File]::WriteAllLines((Join-Path $S "telas-$name-app.log"), $appLines, $utf8)
    Start-Sleep -Milliseconds 500
    Remove-Item -LiteralPath $script:tmp -Recurse -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $script:tmp) { Say "AVISO: a pasta temporária ficou: $script:tmp" }
  }
}
# -WindowMonitor: o cursor volta para onde estava (uma vez por caso).
function RestoreCursor {
  if ($script:cursorBefore) { [Q66Win]::SetCursorPos($script:cursorBefore.X, $script:cursorBefore.Y) | Out-Null; $script:cursorBefore = $null }
}
# -WindowMonitor (L.34): a janela principal na tela escolhida, inteira dentro da área útil dela (a moldura visível), com a
# escala da tela e o tamanho lógico no registro.
function CheckWindowScreen($win, [string]$what = "janela principal") {
  $h = Hwnd $win
  $wa = $script:windowScreen.WorkingArea
  $zoom = ScreenZoom $script:windowScreen
  # A janela já com o tamanho final: o WPF troca a escala depois de abrir (WM_DPICHANGED).
  Start-Sleep -Milliseconds 800
  $f = [Q66Win]::Frame($h)
  $inside = $f.L -ge $wa.X -and $f.T -ge $wa.Y -and $f.R -le $wa.Right -and $f.B -le $wa.Bottom
  $detail = "janela $($f.R - $f.L)x$($f.B - $f.T) em ($($f.L),$($f.T)), $([int][Math]::Round(($f.R - $f.L) / $zoom))x$([int][Math]::Round(($f.B - $f.T) / $zoom)) lógicos; área útil $($wa.Width)x$($wa.Height) em ($($wa.X),$($wa.Y)) a $([int][Math]::Round($zoom * 100))%"
  Step "$what inteira na tela -WindowMonitor $WindowMonitor" $inside $detail
  # Centrada na área útil, com o tamanho da janela em pixels (WindowSizes.CenteredOrigin: o retângulo inteiro da janela,
  # com a borda invisível; 2 px de folga). Na 1ª rodada a 125 % (2026-11-27) o WPF centrou com o tamanho lógico como se
  # fosse pixel, e a janela passou da tela pela direita e por baixo.
  $r = New-Object Q66Win+RECT; [Q66Win]::GetWindowRect($h, [ref]$r) | Out-Null
  $rw = $r.R - $r.L; $rh = $r.B - $r.T
  $ex = if ($rw -ge $wa.Width) { $wa.X } else { [Math]::Min([Math]::Max([int]($wa.X + [Math]::Floor($wa.Width / 2)) - [int][Math]::Floor($rw / 2), $wa.X), $wa.Right - $rw) }
  $ey = if ($rh -ge $wa.Height) { $wa.Y } else { [Math]::Min([Math]::Max([int]($wa.Y + [Math]::Floor($wa.Height / 2)) - [int][Math]::Floor($rh / 2), $wa.Y), $wa.Bottom - $rh) }
  $centered = [Math]::Abs($r.L - $ex) -le 2 -and [Math]::Abs($r.T - $ey) -le 2
  Step "$what centrada na área útil" $centered "janela ${rw}x$rh em ($($r.L),$($r.T)); esperado ($ex,$ey)"
}
# Depois de abrir: a janela principal ou o motivo de não ter aparecido.
function OpenedMain {
  $win = MainWindow
  RestoreCursor
  if (-not $win) {
    $state = if ($script:app.HasExited) { "o app fechou (código $($script:app.ExitCode)): confira o Smart App Control e o log de eventos" } else { "o app continua aberto" }
    Step "janela principal" $false "não apareceu em 30 s; $state"
    return $null
  }
  Step "app aberto na pasta temporária" (WaitFor { @(AppLog).Count -gt 0 } 5000)
  if ($script:windowScreen) { CheckWindowScreen $win }
  return $win
}

# --- intro ---------------------------------------------------------------------------------------------------------
# A chave Run do Windows (iniciar com o Windows): o roteiro não toca na chave "Iniciar com o Windows", e o valor tem de
# ficar como estava (com o app instalado, ele aponta para o app de verdade).
function RunValue {
  try { return [string](Get-ItemProperty -LiteralPath "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" -Name "PitWallHUD" -ErrorAction Stop).PitWallHUD } catch { return "<sem valor>" }
}
# A escala com que o perfil novo nasceu: a do log "Perfil novo: overlays a N%" do próprio app, e não uma cópia da conta
# (a conta é o InitialOverlayScale.For, e os números dela estão no InitialOverlayScaleTests; docs/05 §5.23). O resumo
# da introdução e o perfil têm de bater com ela. Sem a linha no log em 10 s, -1 (os passos que a usam falham).
function ExpectedScale {
  $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
  $zoom = [Q66Win]::ZoomAt($b.X + 1, $b.Y + 1)
  if ($zoom -le 0) { $zoom = 1.0 }
  $logical = $b.Height / $zoom
  $percent = -1
  $script:newProfilePercent = $null
  WaitFor { $line = @(AppLog | Where-Object { $_ -match 'Perfil novo: overlays a (\d+)%' }) | Select-Object -First 1; if ($line -and $line -match 'Perfil novo: overlays a (\d+)%') { $script:newProfilePercent = [int]$Matches[1] }; $line } 10000 | Out-Null
  if ($script:newProfilePercent) { $percent = $script:newProfilePercent }
  [pscustomobject]@{ Percent = $percent; Text = "$($b.Width)x$($b.Height) a $([Math]::Round($zoom * 100))% ($([Math]::Round($logical)) px lógicos de altura)" }
}
# Os nomes de um elemento e dos descendentes na visão crua do UI Automation (RawViewWalker), até $depth níveis: os
# textos de um ControlTemplate (o cartão do pacote) não aparecem na visão de controles, que o FindAll usa.
function RawNames($el, [int]$depth = 8) {
  $walker = [System.Windows.Automation.TreeWalker]::RawViewWalker
  $out = New-Object System.Collections.Generic.List[string]
  $stack = New-Object System.Collections.Stack
  $stack.Push(@($el, 0))
  while ($stack.Count -gt 0) {
    $item = $stack.Pop(); $node = $item[0]; $level = [int]$item[1]
    try { $name = [string]$node.Current.Name; if ($name) { $out.Add($name) } } catch { }
    if ($level -ge $depth) { continue }
    $child = $walker.GetFirstChild($node)
    while ($child) { $stack.Push(@($child, ($level + 1))); $child = $walker.GetNextSibling($child) }
  }
  $out
}
# O cartão de um pacote na introdução (passo 4): um RadioButton sem Content, com o nome do pacote só no ControlTemplate.
# Acha pelo texto na visão crua; sem ele, pela ordem do enum OverlayPack (Mínimo, Essencial, Completo), da esquerda
# para a direita. $script:packVia diz o caminho.
$packKeys = @("Onb.Pack.Minimal", "Onb.Pack.Essential", "Onb.Pack.Complete")
function PackRadios($win) {
  @($win.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty $CT::RadioButton)) | Where-Object { (Shown $_) -and -not $_.Current.Name } |
      Sort-Object { $_.Current.BoundingRectangle.X })
}
function PackRadio($win, [string]$key) {
  $radios = @(PackRadios $win)
  foreach ($r in $radios) { if (@(RawNames $r) -contains $T[$key]) { $script:packVia = "pelo texto (visão crua)"; return $r } }
  $i = [Array]::IndexOf($packKeys, $key)
  if ($radios.Count -eq $packKeys.Count -and $i -ge 0) { $script:packVia = "pela ordem ($($i + 1)º de $($radios.Count))"; return $radios[$i] }
  $script:packVia = "não achado ($($radios.Count) cartões)"
  return $null
}
function PackSelected($win, [string]$key) {
  $r = PackRadio $win $key
  $r -and [bool]$r.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected
}
function SelectPack($win, [string]$key) {
  $r = PackRadio $win $key
  if (-not $r) { return $false }
  $r.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
  return $true
}
# Uma linha do resumo do "Pronto": a linha é um item do ItemsControl, e o UI Automation pode mostrar só o ToString do
# record ("SummaryRow { Key = …, Value = … }") em vez dos TextBlocks; vale qualquer um dos dois.
function SummaryHas($win, [string]$key, [string]$value) {
  ((HasText $win $key) -and (HasText $win $value)) -or (HasText $win "SummaryRow { Key = $key, Value = $value }")
}
function OnboardingWindow {
  $script:onbWin = $null
  $skips = @($TL.Values | ForEach-Object { $_["Onb.Skip"] })
  WaitFor {
    $script:onbWin = AppWindows | Where-Object { $w = $_; $_.Current.Name -eq $T["App.Name"] -and @($skips | Where-Object { HasText $w $_ }).Count -gt 0 } | Select-Object -First 1
    $null -ne $script:onbWin
  } 30000 | Out-Null
  $script:onbWin
}
$bodyIntro = {
  $expected = ExpectedScale
  Say "monitor principal: $($expected.Text) · escala esperada $($expected.Percent)%"
  $win = OnboardingWindow
  if (-not $win) {
    $state = if ($script:app.HasExited) { "o app fechou (código $($script:app.ExitCode)): confira o Smart App Control e o log de eventos" } else { "o app continua aberto" }
    Step "introdução na primeira abertura" $false "não apareceu em 30 s; $state"
    return
  }
  Step "introdução na primeira abertura (pasta vazia)" $true
  # -WindowMonitor (L.34): a introdução também abre na tela do mouse e encolhe para caber nela.
  RestoreCursor
  if ($script:windowScreen) { CheckWindowScreen $win "introdução" }
  Step "a janela principal não aparece antes de concluir" ($null -eq (AppWindows | Where-Object { $null -ne (RadioFor $_ $T["Nav.About"]) } | Select-Object -First 1))
  # 1. Boas-vindas: escolhe Português (os textos do roteiro são os do .resx neutro).
  Step "idioma '$($T['Lang.Portuguese'])'" (SelectRadio $win $T["Lang.Portuguese"])
  Step "passo 1: '$($T['Onb.WelcomeTitle'])'" (WaitFor { HasText $win $T["Onb.WelcomeTitle"] } 5000)
  Shot $win "1-boas-vindas"
  PressKey $win "Onb.Begin"
  # 2. Nome.
  Step "passo 2: '$($T['Onb.NameTitle'])'" (WaitFor { HasText $win $T["Onb.NameTitle"] } 5000)
  $nameBox = Field $win "Onb.NameLabel"
  if ($nameBox) { SetText $nameBox "Piloto Teste" }
  Step "nome 'Piloto Teste' na prévia" (WaitFor { HasMatch $win 'Teste' } 5000)
  Shot $win "2-nome"
  PressKey $win "Onb.Continue"
  # 3. Jogo: o cartão traz o nome do jogo (docs/03 §7: a introdução mostra o jogo encontrado).
  Step "passo 3: '$($T['Onb.GameTitle'])'" (WaitFor { HasText $win $T["Onb.GameTitle"] } 5000)
  Step "cartão do jogo" (HasText $win "iRacing")
  Shot $win "3-jogo"
  PressKey $win "Onb.Continue"
  # 4. Overlays: o Essencial vem marcado; o roteiro escolhe o Mínimo (Relative e Radar).
  Step "passo 4: '$($T['Onb.OvTitle'])'" (WaitFor { HasText $win $T["Onb.OvTitle"] } 5000)
  # L.23: os pacotes e a tela dos overlays num passo só, sem rolagem a 1100×720 (a foto mostra o passo inteiro).
  Step "passo 4: '$($T['Onb.ScreenQuestion'])' no mesmo passo" (HasText $win $T["Onb.ScreenQuestion"])
  Step "'$($T['Onb.Pack.Essential'])' marcado de início" (PackSelected $win "Onb.Pack.Essential") "cartão achado $script:packVia"
  Step "escolher '$($T['Onb.Pack.Minimal'])'" ((SelectPack $win "Onb.Pack.Minimal") -and (WaitFor { PackSelected $win "Onb.Pack.Minimal" } 3000)) "cartão achado $script:packVia"
  Shot $win "4-overlays"
  PressKey $win "Onb.Continue"
  # 5. Preferências: nada é tocado; "Iniciar com o Windows" tem de vir desligado.
  Step "passo 5: '$($T['Onb.PrefTitle'])'" (WaitFor { HasText $win $T["Onb.PrefTitle"] } 5000)
  $startup = CheckFor $win "Settings.StartWithWindows"
  Step "'$($T['Settings.StartWithWindows'])' desligado (não é tocado)" ($startup -and -not (ToggleOn $startup))
  Shot $win "5-preferencias"
  PressKey $win "Onb.Finish"
  # 6. Pronto: título com o primeiro nome, resumo com o pacote e a escala.
  $doneTitle = $T["Onb.DoneTitleName"] -f "Piloto"
  Step "passo 6: '$doneTitle'" (WaitFor { HasText $win $doneTitle } 5000)
  # A linha do pacote no resumo tem a chave "Overlays" (fixa no OnboardingViewModel) e o nome do pacote.
  Step "'$($T['Onb.Summary'])' com o pacote '$($T['Onb.Pack.Minimal'])'" ((HasText $win $T["Onb.Summary"]) -and (SummaryHas $win "Overlays" $T["Onb.Pack.Minimal"])) "$(@(Matching $win 'Overlays') -join ' | ')"
  $scaleText = $T["Onb.ScaleValue"] -f $expected.Percent
  Step "resumo: '$($T['Onb.Scale'])' = '$scaleText'" (SummaryHas $win $T["Onb.Scale"] $scaleText) "$(@(Matching $win '%') -join ' | ')"
  Shot $win "6-pronto"
  PressKey $win "Onb.GoApp"
  # Depois: a janela principal, o settings.json, o perfil e o log.
  Step "'$($T['Onb.GoApp'])' fecha a introdução" (WaitFor { $null -eq (AppWindows | Where-Object { HasText $_ $T["Onb.Skip"] } | Select-Object -First 1) } 8000)
  $main = MainWindow 10000
  Step "janela principal aberta" ($null -ne $main)
  if ($main) { Shot $main "janela-principal" }
  $settingsFile = Join-Path $script:data "settings.json"
  Step "settings.json: introdução feita, nome e Português" (WaitFor { $j = ReadJson $settingsFile; $j -and $j.onboardingDone -eq $true -and $j.userName -ceq "Piloto Teste" -and $j.language -eq "Portuguese" } 5000)
  $js = ReadJson $settingsFile
  Step "settings.json: iniciar com o Windows desligado" ($js -and $js.startup.startWithWindows -ne $true)
  $profileFile = Join-Path $script:data "profiles\Padrão.json"
  $packOk = WaitFor {
    $p = ReadJson $profileFile
    $on = @($overlayIds | Where-Object { $p.overlays.$_.enabled -eq $true })
    $p -and ($on -join ",") -eq "standings,relative,radar" -and $p.pack -eq "Minimal"
  } 5000
  $p = ReadJson $profileFile
  $onNow = if ($p) { "$(@($overlayIds | Where-Object { $p.overlays.$_.enabled -eq $true }) -join ', ') · pacote $($p.pack)" } else { "perfil ilegível" }
  Step "perfil 'Padrão': só Standings, Relative e Radar ligados, e o pacote Mínimo guardado (L.16)" $packOk "ligados: $onNow"
  $scaleNow = if ($p) { [Math]::Round([double]$p.overlays.relative.scale * 100) } else { -1 }
  Step "perfil 'Padrão': escala $($expected.Percent)% nos overlays" ($scaleNow -eq $expected.Percent) "relative.scale = $scaleNow%"
  Step "log: 'Perfil novo: overlays a $($expected.Percent)%'" (AppHas "Perfil novo: overlays a $($expected.Percent)%")
  $runAfter = RunValue
  Step "chave Run do Windows igual à de antes" ($runAfter -ceq $script:runBefore) "antes '$($script:runBefore)', depois '$runAfter'"
  $errs = @(AppErrors)
  Step "log sem [ERR] nem [FTL]" ($errs.Count -eq 0) ($errs -join " | ")
}

# --- pages-* -------------------------------------------------------------------------------------------------------
# As 5 páginas do menu, com o texto que diz que a página abriu (a Ativação saiu no GR-020.2).
$pages = @(
  @{ Nav = "Nav.Overlays"; Ready = "Overlays.BackgroundOpacity"; Slug = "overlays" },
  @{ Nav = "Nav.Settings"; Ready = "Settings.Appearance"; Slug = "configuracoes" },
  @{ Nav = "Nav.Backup"; Ready = "Bkp.Recent"; Slug = "backup" },
  @{ Nav = "Nav.Help"; Ready = "Help.Faq"; Slug = "ajuda" },
  @{ Nav = "Nav.About"; Ready = "About.Updates"; Slug = "sobre" }
)
# Os botões "Configurar →" habilitados, de cima para baixo e da esquerda para a direita.
function ConfigureButtons($win) {
  @(ButtonsNamed $win $T["Overlays.Configure"]) | Where-Object { $_.Current.IsEnabled } |
    Sort-Object { $r = $_.Current.BoundingRectangle; [Math]::Round($r.Y / 10) * 100000 + $r.X }
}
# O "← Overlays" do topo da tela de configuração: o botão com o texto "Overlays" que não é item do menu.
function BackButton($win) {
  foreach ($el in @(Named $win $T["Nav.Overlays"])) {
    if (Ancestor $el $CT::RadioButton 3) { continue }
    $b = Ancestor $el $CT::Button 3
    if ($b) { return $b }
  }
  return $null
}
# "Mostrar em" (L.19): as três caixas Treino · Quali · Corrida da tela de configuração aberta, na ordem. Ficam na seção
# "Quando aparece" (L.22), igual nos 9. Só caixas de marcar (CheckBox): as pílulas de cenário da prévia são RadioButton e
# ficam de fora.
function ShowInMarks($win) {
  @("ShowIn.Practice", "ShowIn.Qualify", "ShowIn.Race") | ForEach-Object { CheckFor $win $_ }
}
# Abre a seção "Quando aparece" pelo trilho de seções (o item é um RadioButton com o título como nome; Select do UI
# Automation, como os itens do menu). Não aperta botão nenhum.
function OpenShowInGroup($win) {
  if (-not (SelectRadio $win $T["When.Title"])) { return $false }
  WaitFor { @(ShowInMarks $win | Where-Object { $_ }).Count -eq 3 } 3000
}
function ProfileShowIn([string]$id) {
  $j = ReadJson (Join-Path $script:data "profiles\Padrão.json")
  if ($j -and $j.overlays.$id) { [string]$j.overlays.$id.showIn } else { "" }
}
# A última marcada não desmarca (L.19): desmarca Treino e Quali, confere que Corrida ficou sozinha, apagada, e que o
# perfil gravou só "Race"; tenta desmarcar Corrida (o UI Automation recusa uma caixa desabilitada) e confere que ela
# continua marcada; no fim, marca as três de novo.
function CheckLastMark($win, [string]$id) {
  $marks = @(ShowInMarks $win)
  SetToggle $marks[0] $false
  SetToggle $marks[1] $false
  Step "Mostrar em: Treino e Quali desmarcadas, Corrida sozinha" (WaitFor { (-not (ToggleOn $marks[0])) -and (-not (ToggleOn $marks[1])) -and (ToggleOn $marks[2]) } 3000)
  Step "Mostrar em: Corrida apagada (a última não desmarca)" (-not $marks[2].Current.IsEnabled)
  Step "perfil grava showIn 'Race'" (WaitFor { (ProfileShowIn $id) -eq "Race" } 3000) "showIn '$(ProfileShowIn $id)'"
  Shot $win "mostrar-em-so-corrida"
  try { SetToggle $marks[2] $false } catch { }
  Step "Mostrar em: Corrida continua marcada" ((ToggleOn $marks[2]) -and (ProfileShowIn $id) -eq "Race")
  SetToggle $marks[0] $true
  SetToggle $marks[1] $true
  Step "Mostrar em: as três marcadas de novo" (WaitFor { (ProfileShowIn $id) -eq "Practice, Qualify, Race" } 3000) "showIn '$(ProfileShowIn $id)'"
}
$bodyPages = {
  $win = OpenedMain
  if (-not $win) { return }
  Step "status '$($T['Game.Waiting'])' sem o jogo" (WaitFor { HasText $win $T["Game.Waiting"] } 8000)
  foreach ($page in $pages) {
    $label = $T[$page.Nav]
    Step "página '$label' abre" (Go $win $page.Nav $T[$page.Ready])
    Shot $win $page.Slug
    $mentions = @(GameMentions $win)
    switch ($page.Nav) {
      "Nav.Help" {
        Step "Ajuda cita o jogo (perguntas do jogo)" ($mentions.Count -gt 0)
        # O filtro do jogo mostra as perguntas dele.
        if (SelectRadio $win $T["Help.Faq.iracing"]) {
          # Com o filtro do jogo, o grupo Geral some e o do jogo fica.
          Step "filtro '$($T['Help.Faq.iracing'])' nas perguntas" (WaitFor { (HasText $win $T["Help.Faq.iracing.Desc"]) -and -not (HasText $win $T["Help.Faq.general.Desc"]) } 3000)
          Shot $win "ajuda-perguntas-do-jogo"
          SelectRadio $win $T["Help.Faq.All"] | Out-Null
        }
        else { Step "filtro '$($T['Help.Faq.iracing'])' nas perguntas" $false "pílula não encontrada" }
        # GR-020.2: sem formulário nem servidor; os dois botões abrem a issue no GitHub, no navegador (não são clicados).
        Step "Ajuda: '$($T['Help.ReportProblem'])' e '$($T['Help.Suggest'])'" ((Button $win "Help.ReportProblem") -and (Button $win "Help.Suggest"))
        Step "Ajuda: o texto diz que vai pelo GitHub" (HasText $win $T["Help.MoreHelpDesc"])
        $edits = @($win.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty $CT::Edit)) | Where-Object { Shown $_ } | ForEach-Object { $_.Current.Name })
        Step "Ajuda: nenhum campo de texto além da busca (o formulário saiu)" ($edits.Count -eq 1 -and $edits[0] -ceq $T["Help.SearchLabel"]) ($edits -join " | ")
      }
      "Nav.Settings" {
        Step "'$label' não cita o jogo" ($mentions.Count -eq 0) ($mentions -join " | ")
        # L.23: o trilho de seções; "Tela dos overlays" abre pelo trilho (Select), com a frase "Agora" e o rodapé da numeração.
        if (SelectRadio $win $T["Screen.Group"]) {
          Step "Configurações › '$($T['Screen.Group'])' abre pelo trilho" (WaitFor { (HasText $win $T["Screen.Now"]) -and (HasText $win $T["Screen.Numbering"]) } 3000)
          Shot $win "configuracoes-tela-dos-overlays"
          $screenMentions = @(GameMentions $win)
          Step "'$($T['Screen.Group'])' não cita o jogo" ($screenMentions.Count -eq 0) ($screenMentions -join " | ")
          SelectRadio $win $T["Settings.Appearance"] | Out-Null
        }
        else { Step "Configurações › '$($T['Screen.Group'])' no trilho" $false "item do trilho não encontrado" }
      }
      "Nav.About" {
        $others = @($mentions | Where-Object { $_ -cne $T["About.Brands.2"] })
        Step "Sobre: o jogo só no aviso de marcas (Créditos)" ($others.Count -eq 0) ($others -join " | ")
        # GR-020.1: o link discreto da doação (decisão 4); GR-020.2: o código-fonte. Não são clicados (abririam o navegador).
        Step "Sobre: '$($T['About.Kofi'])'" (HasText $win $T["About.Kofi"])
        Step "Sobre: '$($T['About.Source'])'" ($null -ne (Button $win "About.Source"))
      }
      default { Step "'$label' não cita o jogo" ($mentions.Count -eq 0) ($mentions -join " | ") }
    }
    # GR-020.1 (tudo grátis): nenhuma página fala em apoiador.
    $sup = @(SupporterMentions $win)
    Step "'$label' não fala em apoiador" ($sup.Count -eq 0) ($sup -join " | ")
  }
  # As telas de configuração de cada overlay.
  Step "voltar para '$($T['Nav.Overlays'])'" (Go $win "Nav.Overlays" $T["Overlays.BackgroundOpacity"])
  # GR-020.1: sem selo de extras nos cartões e sem o botão "Extras de apoiador" (o selo "2 extras" da L.31 saiu).
  $badges = @(Matching $win '^\d+ extras?\b' | Sort-Object -Unique)
  Step "Overlays: nenhum selo de extras" ($badges.Count -eq 0) ($badges -join " | ")
  $count = @(ConfigureButtons $win).Count
  Step "botões '$($T['Overlays.Configure'])' habilitados: $count" ($count -ge 1)
  for ($i = 0; $i -lt $count; $i++) {
    $btn = @(ConfigureButtons $win)[$i]
    if (-not $btn) { Step "configurar o overlay $($i + 1)" $false "botão sumiu"; continue }
    PressEl $btn "Overlays.Configure"
    $opened = WaitFor { HasText $win $T["Cfg.Preview"] } 8000
    Step "tela de configuração $($i + 1) abre ('$($T['Cfg.Preview'])')" $opened
    if ($opened) {
      Shot $win ("config-{0}" -f ($i + 1))
      $mentions = @(GameMentions $win)
      Step "configuração $($i + 1) não cita o jogo" ($mentions.Count -eq 0) ($mentions -join " | ")
      # O esqueleto comum (L.22): no trilho, "Quando aparece" e "Aparência". O "Abrir tudo" saiu do app na L.23 (a chave
      # Common.OpenAll não existe mais no .resx).
      $rail = @("When.Title", "Std.Cfg.TabLook") | Where-Object { RadioFor $win $T[$_] }
      Step "configuração $($i + 1): trilho com '$($T['When.Title'])' e '$($T['Std.Cfg.TabLook'])'" (@($rail).Count -eq 2) ($rail -join ", ")
      # O Standings é o que tem a seção Classes (a primeira, aberta ao entrar).
      $isStandings = [bool](RadioFor $win $T["Std.Cfg.TabClasses"])
      # GR-020.1: a barra sem "N extras de apoiador" nem "Tudo grátis", e nenhuma seção com selo de apoiador (a
      # Estratégia e o Planejador do Combustível são de todos).
      $sup = @(SupporterMentions $win)
      Step "configuração $($i + 1): não fala em apoiador" ($sup.Count -eq 0) ($sup -join " | ")
      # A barra da prévia (L.24): "Sessão" com Treino · Quali · Corrida (rádios; as caixas do "Mostrar em" são outras) e, no
      # Standings, "Caber · N%" / "Tamanho real". Só lê a tela: nenhum clique.
      $sessions = @("ShowIn.Practice", "ShowIn.Qualify", "ShowIn.Race") | Where-Object { RadioFor $win $T[$_] }
      Step "configuração $($i + 1): prévia com '$($T['Cfg.PreviewSession'])' e as três sessões" ((HasText $win $T["Cfg.PreviewSession"]) -and @($sessions).Count -eq 3) ($sessions -join ", ")
      if ($isStandings) {
        Step "configuração $($i + 1) (Standings): '$($T['Cfg.PreviewReal'])' na barra da prévia" ([bool](RadioFor $win $T["Cfg.PreviewReal"]))
      }
      # O "Mostrar em" (L.19): abre "Quando aparece" e fotografa as três caixas, todas marcadas no perfil do roteiro.
      $found = OpenShowInGroup $win
      $marks = @(ShowInMarks $win | Where-Object { $_ })
      Step "configuração $($i + 1): '$($T['Cfg.ShowIn'])' com as três caixas marcadas" ([bool]$found -and $marks.Count -eq 3 -and @($marks | Where-Object { ToggleOn $_ }).Count -eq 3) "$($marks.Count) caixas"
      # O Radar (L.22): o passo 2, Aparecer, na mesma seção, com as três escolhas e a caixa Resultado em cima.
      if (RadioFor $win $T["Rad.Cfg.Appear.CarsApproaching"]) {
        $appear = @("Rad.Cfg.Appear.Always", "Rad.Cfg.Appear.CarsNearby", "Rad.Cfg.Appear.CarsApproaching") | Where-Object { RadioFor $win $T[$_] }
        Step "configuração $($i + 1) (Radar): '$($T['Rad.Cfg.Appear'])' com as três escolhas" (@($appear).Count -eq 3) ($appear -join ", ")
        Step "configuração $($i + 1) (Radar): caixa '$($T['When.Result'])'" (HasText $win $T["When.Result"])
        # A sequência embaixo da prévia (L.24) termina em "O Radar aparece" ou "O Radar não aparece", conforme a cena.
        Step "configuração $($i + 1) (Radar): a sequência da prévia" ((HasText $win $T["Rad.Seq.Shows"]) -or (HasText $win $T["Rad.Seq.Hides"]))
      }
      Shot $win ("config-{0}-mostrar-em" -f ($i + 1))
      if ($isStandings -and $marks.Count -eq 3) { CheckLastMark $win "standings" }
    }
    PressEl (BackButton $win) "Nav.Overlays"
    if (-not (WaitFor { HasText $win $T["Overlays.BackgroundOpacity"] } 8000)) { Step "voltar da configuração $($i + 1)" $false; break }
  }
  # GR-020.2: sem a Ativação no menu.
  Step "menu sem a Ativação" (-not (HasMatch $win '^(Ativação|Activation|Activación)$'))
  $errs = @(AppErrors)
  Step "log sem [ERR] nem [FTL] depois de todas as telas" ($errs.Count -eq 0) ($errs -join " | ")
  $runAfter = RunValue
  Step "chave Run do Windows igual à de antes" ($runAfter -ceq $script:runBefore) "antes '$($script:runBefore)', depois '$runAfter'"
}

# --- edit-background (mouse) ---------------------------------------------------------------------------------------
# Os overlays ligados no perfil deste caso (os outros aparecem como fantasmas tracejados no modo edição).
$editOverlays = @("standings", "relative", "fuel", "session")
# As janelas do app (Win32): overlays pelo título (o id), fundos do modo edição sem título e do tamanho de um monitor.
function VisibleTop {
  if (-not $script:app -or $script:app.HasExited) { return @() }
  @([Q66Win]::TopWindows([uint32]$script:app.Id) | Where-Object { [Q66Win]::IsWindowVisible($_) })
}
function RectOf([IntPtr]$h) { $r = New-Object Q66Win+RECT; [Q66Win]::GetWindowRect($h, [ref]$r) | Out-Null; $r }
function OverlayHandle([string]$id) { @(VisibleTop | Where-Object { [Q66Win]::TitleOf($_) -ceq $id }) | Select-Object -First 1 }
function Backdrops {
  $screens = @([System.Windows.Forms.Screen]::AllScreens | ForEach-Object { $_.Bounds })
  @(VisibleTop | Where-Object {
      $h = $_
      $r = RectOf $h
      [Q66Win]::TitleOf($h) -eq "" -and @($screens | Where-Object { $_.X -eq $r.L -and $_.Y -eq $r.T -and $_.Width -eq ($r.R - $r.L) -and $_.Height -eq ($r.B - $r.T) }).Count -gt 0
    })
}
# A etiqueta "x … · y … · L×A · N%" visível em algum overlay (o selecionado).
function SelectedLabels {
  $pattern = FormatPattern $T["Edit.Coords"]
  @(foreach ($id in $overlayIds) {
      $h = OverlayHandle $id
      if (-not $h) { continue }
      $el = $AE::FromHandle([IntPtr]$h)
      if (@(Matching $el $pattern).Count -gt 0) { $id }
    })
}
function CursorAt { $p = New-Object Q66Win+POINT; [Q66Win]::GetCursorPos([ref]$p) | Out-Null; $p }
# Um clique num ponto conferido: o ponto tem de ser da janela esperada do app (Win32 WindowFromPoint, a janela de
# primeiro nível); o cursor vai até lá e é conferido de novo; aperta e solta o botão esquerdo; o cursor volta para onde
# estava. Se o cursor não ficar no ponto (alguém mexeu no mouse), o clique não conta, o cursor fica com a pessoa e os
# cliques seguintes da rodada não são feitos. O motivo de um clique não feito fica em $script:clickNote.
$script:mouseStopped = $false
function SafeClick([int]$x, [int]$y, [IntPtr]$expect) {
  $script:clickNote = ""
  if ($script:mouseStopped) { $script:clickNote = "clique não feito: o mouse foi mexido num clique anterior"; return $false }
  if ((DialogState) -ne "fechada") { CloseDialog; $script:clickNote = "uma caixa do Windows estava aberta"; return $false }
  $appPid = [uint32]$script:app.Id
  if ([Q66Win]::RootAt($x, $y) -ne $expect -or [Q66Win]::PidAt($x, $y) -ne $appPid) { $script:clickNote = "o ponto ($x, $y) não é da janela esperada do app: clique não feito"; return $false }
  $before = CursorAt
  [Q66Win]::SetCursorPos($x, $y) | Out-Null
  Start-Sleep -Milliseconds 200
  # A conferência (cursor no ponto e a janela do ponto) e o clique ficam juntos no C#, sem o PowerShell no meio: o
  # botão desce e sobe no ponto conferido (SendInput absoluto), não onde o cursor estiver.
  $result = [Q66Win]::ClickAt($x, $y, $expect, $appPid)
  switch ($result) {
    "ok" { [Q66Win]::SetCursorPos($before.X, $before.Y) | Out-Null; return $true }
    "cursor-fora" { $script:mouseStopped = $true; $script:clickNote = "o cursor não ficou no ponto (mouse mexido): clique não feito" }
    "mexeu" { $script:mouseStopped = $true; $script:clickNote = "o mouse foi mexido durante o clique" }
    "janela" { [Q66Win]::SetCursorPos($before.X, $before.Y) | Out-Null; $script:clickNote = "a janela no ponto mudou: clique não feito" }
    default { [Q66Win]::SetCursorPos($before.X, $before.Y) | Out-Null; $script:clickNote = "o Windows recusou o clique ($result)" }
  }
  return $false
}
# Um ponto do fundo do modo edição no monitor do fundo dado: dentro da área útil, abaixo da faixa (200 px do topo),
# a 60 px de qualquer janela visível do app que não seja um fundo, e com o próprio fundo em WindowFromPoint.
function BackgroundPoint([IntPtr]$backdrop) {
  $b = RectOf $backdrop
  $screen = [System.Windows.Forms.Screen]::FromHandle($backdrop)
  $work = $screen.WorkingArea
  $blocks = @(VisibleTop | Where-Object { @(Backdrops) -notcontains $_ } | ForEach-Object { RectOf $_ })
  $top = [Math]::Max($work.Y, $b.T) + 200; $bottom = [Math]::Min($work.Bottom, $b.B) - 40
  $left = [Math]::Max($work.X, $b.L) + 40; $right = [Math]::Min($work.Right, $b.R) - 40
  for ($y = $bottom; $y -ge $top; $y -= 40) {
    for ($x = $left; $x -le $right; $x += 40) {
      $clear = @($blocks | Where-Object { $x -ge ($_.L - 60) -and $x -le ($_.R + 60) -and $y -ge ($_.T - 60) -and $y -le ($_.B + 60) }).Count -eq 0
      if ($clear -and [Q66Win]::RootAt($x, $y) -eq $backdrop) { return [pscustomobject]@{ X = $x; Y = $y } }
    }
  }
  return $null
}
$bodyEditBackground = {
  $win = OpenedMain
  if (-not $win) { return }
  PressKey $win "Head.EditMode"
  Step "modo edição ligado pelo botão '$($T['Head.EditMode'])'" (WaitFor { AppHas "Modo edição ligado" } 5000)
  # A janela principal sai da frente (o fundo e os overlays ficam por cima de tudo de qualquer jeito).
  try { $win.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState([System.Windows.Automation.WindowVisualState]::Minimized) } catch { }
  Start-Sleep -Seconds 2
  $backs = @(Backdrops)
  Step "fundo do modo edição aberto" ($backs.Count -ge 1) "$($backs.Count) fundo(s)"
  $target = OverlayHandle "session"
  if (-not $target -or $backs.Count -eq 0) { Step "overlay 'session' e fundo achados" $false; return }
  $tr = RectOf $target
  $screenRect = [System.Windows.Forms.Screen]::FromHandle($target).Bounds
  Step "nenhum overlay selecionado ao entrar" (@(SelectedLabels).Count -eq 0) (@(SelectedLabels) -join ", ")
  # 1) Clique no meio do overlay Sessão: seleciona (a etiqueta aparece) e não mexe a posição.
  $cx = [int](($tr.L + $tr.R) / 2); $cy = [int](($tr.T + $tr.B) / 2)
  $clicked = SafeClick $cx $cy $target
  Step "clique no overlay 'session' ($cx, $cy)" $clicked $script:clickNote
  if (-not $clicked) { return }
  Step "o overlay clicado fica selecionado (etiqueta '$($T['Edit.Coords'])')" (WaitFor { @(SelectedLabels) -contains "session" } 3000) (@(SelectedLabels) -join ", ")
  $tr2 = RectOf $target
  Step "o clique não moveu o overlay" ($tr2.L -eq $tr.L -and $tr2.T -eq $tr.T) "antes ($($tr.L),$($tr.T)), depois ($($tr2.L),$($tr2.T))"
  ShotAppArea $screenRect "selecionado"
  # 2) Clique no fundo, longe dos overlays e da faixa, no monitor do overlay.
  $back = @($backs | Where-Object { $r = RectOf $_; $cx -ge $r.L -and $cx -lt $r.R -and $cy -ge $r.T -and $cy -lt $r.B }) | Select-Object -First 1
  if (-not $back) { $back = $backs[0] }
  $pt = BackgroundPoint $back
  if (-not $pt) { Step "ponto livre no fundo do modo edição" $false "nenhum ponto a 60 px dos overlays"; return }
  $clicked = SafeClick $pt.X $pt.Y $back
  Step "clique no fundo ($($pt.X), $($pt.Y))" $clicked $script:clickNote
  if (-not $clicked) { return }
  Step "o clique no fundo tira a seleção" (WaitFor { @(SelectedLabels).Count -eq 0 } 3000) (@(SelectedLabels) -join ", ")
  Start-Sleep -Milliseconds 500
  Step "o modo edição continua ligado" ((-not (AppHas "Modo edição desligado")) -and @(Backdrops).Count -ge 1)
  # Os overlays ligados continuam por cima do fundo (OverlayManager: o fundo ativado vinha para a frente e escondia os
  # overlays). Só os ligados: o fantasma tracejado de um desligado pode ser transparente no meio e deixar o clique passar.
  $under = @(foreach ($id in $editOverlays) {
      $h = OverlayHandle $id
      if (-not $h) { continue }
      $r = RectOf $h
      $mx = [int](($r.L + $r.R) / 2); $my = [int](($r.T + $r.B) / 2)
      if ([Q66Win]::RootAt($mx, $my) -ne $h) { $id }
    })
  Step "os overlays continuam por cima do fundo" ($under.Count -eq 0) ($under -join ", ")
  ShotAppArea $screenRect "fundo-clicado"
  # 3) Sai pelo "Concluir" da faixa (UI Automation, sem mouse).
  $done = $null
  foreach ($h in @(Backdrops)) { $done = @(ButtonsNamed ($AE::FromHandle([IntPtr]$h)) $T["Edit.Done"]) | Select-Object -First 1; if ($done) { break } }
  PressEl $done "Edit.Done"
  Step "'$($T['Edit.Done'])' sai do modo edição" (WaitFor { (AppHas "Modo edição desligado") -and @(Backdrops).Count -eq 0 } 5000)
}

# --- Execução ------------------------------------------------------------------------------------------------------
Say "Telas do app · build Debug · Smart App Control: $sacText · fotos e registros em $S"
Say "Casos: $($todo -join ', ')"
Say "Telas (numeração do app): $screensText"
if ($script:windowScreen) { Say "-WindowMonitor ${WindowMonitor}: a janela abre na tela $($script:windowScreen.Bounds.Width)x$($script:windowScreen.Bounds.Height) em ($($script:windowScreen.Bounds.X),$($script:windowScreen.Bounds.Y)) a $([int][Math]::Round((ScreenZoom $script:windowScreen) * 100))% (o cursor vai até lá antes de cada app, sem clicar, e volta)" }
if ($todo -contains "edit-background") { Say "ATENÇÃO: o caso edit-background USA O MOUSE (dois cliques no modo edição: um num overlay e um no fundo). Não mexa no mouse durante ele; se mexer, o clique não conta e o roteiro não clica mais." }
foreach ($c in $todo) {
  if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { Say "iRacing aberto: parando antes do caso $c"; $script:results.Add("FALHOU · $c · iRacing aberto: caso não rodado"); break }
  switch ($c) {
    "intro" { Run-Case $c @{ Fresh = $true } $bodyIntro }
    "pages-pt" { Run-Case $c @{ Language = "Portuguese"; Lang = "pt"; Overlays = @("standings", "relative", "fuel") } $bodyPages }
    "pages-en" { Run-Case $c @{ Language = "English"; Lang = "en"; Overlays = @("standings", "relative", "fuel") } $bodyPages }
    "pages-es" { Run-Case $c @{ Language = "Spanish"; Lang = "es"; Overlays = @("standings", "relative", "fuel") } $bodyPages }
    "edit-background" { Run-Case $c @{ Language = "Portuguese"; Lang = "pt"; Overlays = $editOverlays } $bodyEditBackground }
    default { $script:results.Add("FALHOU · '$c' · caso desconhecido: não rodou"); Say "caso desconhecido: '$c'" }
  }
  # Nada fica aberto entre um caso e outro.
  if (-not (WaitFor { -not (Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue) } 10000 -NoGameCheck)) {
    Say "AVISO: ainda há PitWallHUD aberto; parando aqui"
    $script:results.Add("FALHOU · $c · processo ainda aberto; casos seguintes não rodaram"); break
  }
}
$fails = @($script:results | Where-Object { $_ -like "FALHOU*" })
Say ""; Say "=== resumo"
foreach ($line in $script:results) { Say $line }
# Nenhum passo rodado não é sucesso (em 2026-11-15 um erro de nome fez o roteiro da parte 1 pular todos os casos).
$verdict = if ($script:results.Count -eq 0) { "FALHOU (nenhum passo rodou)" } elseif ($fails.Count -eq 0) { "OK" } else { "FALHOU ($($fails.Count))" }
Say ("RESULTADO: {0} · {1} passos · fotos e registros em {2}" -f $verdict, $script:results.Count, $S)
