param([string]$Monitor = "1920x1080", [int]$Scale = 0, [switch]$WhatIf, [switch]$SelfTest)
# L.34: muda a escala do Windows ("Escala" em Configurações › Sistema › Tela) de UM monitor, para os testes de escala.
# Combinado do Guilherme de 2026-11-27 ("Quando precisar mudar a escala do monitor pode abrir a conf e abrir e mudar
# para os testes"): o Orquestrador pode pôr a 1920×1080 a 125 % ou a 150 % e volta a 100 % no fim; cada rodada na tela
# continua com o "pode rodar" dela. A tela é achada pelo tamanho, de qualquer lado da principal (à direita, como de
# costume, ou à esquerda ou acima, no teste do arrasto da L.40): a posição dela não entra na conta.
# Como: a mesma API que a tela de Configurações usa, DisplayConfigGetDeviceInfo / DisplayConfigSetDeviceInfo com os tipos
# de DPI não documentados (-3 para ler, -4 para gravar), o método das ferramentas abertas desse tipo. O P/Invoke é deste
# roteiro (C# no Add-Type), sem nada baixado. A escala é relativa à recomendada do monitor: a lista do Windows é 100,
# 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 %, a recomendada fica no índice |mínimo relativo|, e a atual é a
# recomendada mais o "atual relativo".
# Travas:
#   - só o monitor de 1920×1080 que não é a principal (-Monitor aceita só 1920x1080): a 2K principal e o ultrawide do
#     jogo ficam intocáveis; com dois 1920×1080, recusa;
#   - só 100, 125 ou 150 (-Scale);
#   - recusa com o iRacing (iRacingSim64DX11) aberto e, como o dpi-scale.ps1, com o PitWall HUD, o SdkSimulator ou o
#     FakeUpdateServer abertos (L.37, decisão 14 da auditoria de 2026-11-27: um app aberto ficaria com a tela mudando
#     por baixo dele);
#   - o processo deste roteiro tem de ficar PerMonitorV2 (SetProcessDpiAwarenessContext, conferido pelo retorno e pelo
#     contexto da thread): sem isso, o Windows entrega as telas em pixels lógicos e a 1920×1080 escalada nem seria
#     achada, ou seria outra. Se não ficar, para antes de ler e de gravar (L.37);
#   - registra a escala antes e depois e confere o resultado lendo de novo (GetDpiForMonitor);
#   - não mexe em mais nada; se o Windows não aplicar a escala sem sair da conta, para e diz (não sai da conta nem
#     reinicia).
# Códigos de saída: 0 feito (ou já estava, ou -WhatIf; no -SelfTest, tudo passou); 1 iRacing aberto; 2 argumentos
# recusados; 3 monitor não achado na configuração de vídeo; 4 o Windows recusou a gravação; 5 a escala lida depois não é
# a pedida; 6 PitWall HUD, SdkSimulator ou FakeUpdateServer aberto; 7 o processo não ficou PerMonitorV2 (nada lido nem
# gravado); 8 o -SelfTest falhou (antes da L.37 era o 1, o mesmo do iRacing).
# -WhatIf: lê e diz o que faria, sem gravar. -SelfTest: só confere as recusas com telas inventadas (a 2K, o ultrawide e a
# 1080p do PC do Guilherme), sem ler nem mudar tela nenhuma; termina em "RESULTADO: OK" ou "FALHOU".
# Rodar: powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\set-scale.ps1 -Monitor 1920x1080 -Scale 125

# A recusa, sem tocar em nada: $screens são objetos com Width, Height, Primary e DeviceName. Devolve o motivo, ou "".
function Refusal($screens, [string]$monitorSpec, [int]$percent) {
  if (@(100, 125, 150) -notcontains $percent) { return "-Scale $percent recusado: só 100, 125 ou 150" }
  if ($monitorSpec -notmatch '^1920[xX×]1080$') { return "-Monitor $monitorSpec recusado: só a 1920x1080 (a 2K principal e o ultrawide do jogo não são tocados)" }
  $found = @($screens | Where-Object { $_.Width -eq 1920 -and $_.Height -eq 1080 })
  if ($found.Count -eq 0) { return "nenhuma tela de 1920x1080" }
  if ($found.Count -gt 1) { return "$($found.Count) telas de 1920x1080: não dá para saber qual (recusado)" }
  if ($found[0].Primary) { return "a 1920x1080 é a tela principal: recusado (a principal não é tocada)" }
  return ""
}
function Pick($screens) { @($screens | Where-Object { $_.Width -eq 1920 -and $_.Height -eq 1080 })[0] }
# O que está aberto e impede de mudar a escala, sem tocar em nada: $running são os nomes dos processos abertos. Devolve
# o código de saída e o motivo, ou 0 e "".
function Blocker([string[]]$running) {
  if ($running -contains "iRacingSim64DX11") { return 1, "iRacing aberto" }
  foreach ($proc in @("PitWallHUD", "SdkSimulator", "FakeUpdateServer")) {
    if ($running -contains $proc) { return 6, "$proc aberto (feche-o antes)" }
  }
  return 0, ""
}

if ($SelfTest) {
  function FakeScreen([int]$w, [int]$h, [bool]$primary, [string]$device) { [pscustomobject]@{ Width = $w; Height = $h; Primary = $primary; DeviceName = $device } }
  $pc = @((FakeScreen 2560 1440 $true "\\.\DISPLAY1"), (FakeScreen 5120 1440 $false "\\.\DISPLAY2"), (FakeScreen 1920 1080 $false "\\.\DISPLAY3"))
  $cases = @(
    @{ Name = "1920x1080 a 125"; Screens = $pc; Monitor = "1920x1080"; Scale = 125; Ok = $true },
    @{ Name = "1920x1080 a 150"; Screens = $pc; Monitor = "1920x1080"; Scale = 150; Ok = $true },
    @{ Name = "1920x1080 de volta a 100"; Screens = $pc; Monitor = "1920x1080"; Scale = 100; Ok = $true },
    @{ Name = "escala 175"; Screens = $pc; Monitor = "1920x1080"; Scale = 175; Ok = $false },
    @{ Name = "escala 110"; Screens = $pc; Monitor = "1920x1080"; Scale = 110; Ok = $false },
    @{ Name = "sem -Scale"; Screens = $pc; Monitor = "1920x1080"; Scale = 0; Ok = $false },
    @{ Name = "a 2K principal"; Screens = $pc; Monitor = "2560x1440"; Scale = 125; Ok = $false },
    @{ Name = "o ultrawide"; Screens = $pc; Monitor = "5120x1440"; Scale = 125; Ok = $false },
    @{ Name = "pelo número da tela"; Screens = $pc; Monitor = "3"; Scale = 125; Ok = $false },
    @{ Name = "1080p principal"; Screens = @((FakeScreen 1920 1080 $true "\\.\DISPLAY1"), (FakeScreen 2560 1440 $false "\\.\DISPLAY2")); Monitor = "1920x1080"; Scale = 125; Ok = $false },
    @{ Name = "duas 1080p"; Screens = @((FakeScreen 2560 1440 $true "\\.\DISPLAY1"), (FakeScreen 1920 1080 $false "\\.\DISPLAY2"), (FakeScreen 1920 1080 $false "\\.\DISPLAY3")); Monitor = "1920x1080"; Scale = 125; Ok = $false },
    @{ Name = "sem 1080p"; Screens = @((FakeScreen 2560 1440 $true "\\.\DISPLAY1")); Monitor = "1920x1080"; Scale = 125; Ok = $false }
  )
  $bad = 0
  foreach ($c in $cases) {
    $why = Refusal $c.Screens $c.Monitor $c.Scale
    $passed = ($why -eq "") -eq $c.Ok
    if (-not $passed) { $bad++ }
    "{0} · {1}: {2}" -f $(if ($passed) { "PASSOU" } else { "FALHOU" }), $c.Name, $(if ($why) { $why } else { "aceito ($(Pick $c.Screens | ForEach-Object { $_.DeviceName }))" })
  }
  # Os processos abertos: o iRacing sai com 1; o app, o simulador e o servidor falso com 6 (L.37).
  $running = @(
    @{ Name = "nada aberto"; Running = @("explorer", "Code"); Code = 0 },
    @{ Name = "iRacing aberto"; Running = @("explorer", "iRacingSim64DX11"); Code = 1 },
    @{ Name = "iRacing e o app abertos"; Running = @("PitWallHUD", "iRacingSim64DX11"); Code = 1 },
    @{ Name = "PitWall HUD aberto"; Running = @("explorer", "PitWallHUD"); Code = 6 },
    @{ Name = "SdkSimulator aberto"; Running = @("SdkSimulator"); Code = 6 },
    @{ Name = "FakeUpdateServer aberto"; Running = @("FakeUpdateServer"); Code = 6 }
  )
  foreach ($c in $running) {
    $code, $why = Blocker $c.Running
    $passed = $code -eq $c.Code
    if (-not $passed) { $bad++ }
    "{0} · {1}: código {2}{3}" -f $(if ($passed) { "PASSOU" } else { "FALHOU" }), $c.Name, $code, $(if ($why) { " ($why)" } else { "" })
  }
  "RESULTADO: $(if ($bad -eq 0) { 'OK' } else { "FALHOU ($bad)" })"
  exit $(if ($bad -eq 0) { 0 } else { 8 })
}

$blockCode, $blockWhy = Blocker @(Get-Process | ForEach-Object { $_.ProcessName })
if ($blockCode -ne 0) { "$blockWhy`: abortado (nada lido nem gravado)"; exit $blockCode }
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class SetScaleQa {
 [DllImport("user32.dll", SetLastError = true)] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] static extern IntPtr GetThreadDpiAwarenessContext();
 [DllImport("user32.dll")] static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);
 // PerMonitorV2 (DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2). "" se o processo ficou nele (pela chamada, ou porque já
 // estava: aí a chamada falha com acesso negado); senão, o motivo.
 public static string MakePerMonitorV2() {
  IntPtr v2 = new IntPtr(-4);
  bool set = SetProcessDpiAwarenessContext(v2);
  int error = set ? 0 : Marshal.GetLastWin32Error();
  if (AreDpiAwarenessContextsEqual(GetThreadDpiAwarenessContext(), v2)) return "";
  return set ? "a chamada deu certo, mas a thread não está em PerMonitorV2" : "SetProcessDpiAwarenessContext falhou (erro " + error + ")"; }
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
 [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
 // A escala efetiva (100 = 100 %) da tela de um ponto, como o app lê.
 public static int PercentAt(int x, int y) {
  POINT p; p.X = x; p.Y = y; uint dx = 96, dy = 96;
  GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out dx, out dy); return (int)Math.Round(dx * 100.0 / 96); }

 [StructLayout(LayoutKind.Sequential)] struct LUID { public uint LowPart; public int HighPart; }
 [StructLayout(LayoutKind.Sequential)] struct SOURCE_INFO { public LUID adapterId; public uint id; public uint modeInfoIdx; public uint statusFlags; }
 [StructLayout(LayoutKind.Sequential)] struct RATIONAL { public uint Numerator; public uint Denominator; }
 [StructLayout(LayoutKind.Sequential)] struct TARGET_INFO { public LUID adapterId; public uint id; public uint modeInfoIdx; public uint outputTechnology;
  public uint rotation; public uint scaling; public RATIONAL refreshRate; public uint scanLineOrdering; public int targetAvailable; public uint statusFlags; }
 [StructLayout(LayoutKind.Sequential)] struct PATH_INFO { public SOURCE_INFO sourceInfo; public TARGET_INFO targetInfo; public uint flags; }
 [StructLayout(LayoutKind.Explicit, Size = 64)] struct MODE_INFO { [FieldOffset(0)] public uint infoType; }
 [StructLayout(LayoutKind.Sequential)] struct HEADER { public int type; public uint size; public LUID adapterId; public uint id; }
 [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SOURCE_NAME { public HEADER header;
  [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string viewGdiDeviceName; }
 // Os dois tipos de DPI não documentados: -3 lê (mínimo, atual e máximo, relativos à recomendada), -4 grava.
 [StructLayout(LayoutKind.Sequential)] struct DPI_GET { public HEADER header; public int minScaleRel; public int curScaleRel; public int maxScaleRel; }
 [StructLayout(LayoutKind.Sequential)] struct DPI_SET { public HEADER header; public int scaleRel; }
 [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
 [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint numPaths, [Out] PATH_INFO[] paths, ref uint numModes, [Out] MODE_INFO[] modes, IntPtr topology);
 [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SOURCE_NAME request);
 [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref DPI_GET request);
 [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo(ref DPI_SET request);
 static readonly int[] Values = { 100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 };

 // A fonte (adaptador e id) do caminho ativo cujo nome do Windows é o dado (\\.\DISPLAY3).
 static bool Find(string device, out LUID adapter, out uint id) {
  adapter = new LUID(); id = 0;
  uint np, nm;
  if (GetDisplayConfigBufferSizes(2, out np, out nm) != 0) return false;
  var paths = new PATH_INFO[np]; var modes = new MODE_INFO[nm];
  if (QueryDisplayConfig(2, ref np, paths, ref nm, modes, IntPtr.Zero) != 0) return false;
  for (int i = 0; i < np; i++) {
   var name = new SOURCE_NAME();
   name.header.type = 1; name.header.size = (uint)Marshal.SizeOf(typeof(SOURCE_NAME));
   name.header.adapterId = paths[i].sourceInfo.adapterId; name.header.id = paths[i].sourceInfo.id;
   if (DisplayConfigGetDeviceInfo(ref name) == 0 && string.Equals(name.viewGdiDeviceName, device, StringComparison.OrdinalIgnoreCase)) {
    adapter = paths[i].sourceInfo.adapterId; id = paths[i].sourceInfo.id; return true; } }
  return false; }

 // { atual, mínima, máxima, recomendada } em %, ou null se o monitor não foi achado ou a leitura falhou.
 public static int[] Get(string device) {
  LUID adapter; uint id;
  if (!Find(device, out adapter, out id)) return null;
  var get = new DPI_GET();
  get.header.type = -3; get.header.size = (uint)Marshal.SizeOf(typeof(DPI_GET)); get.header.adapterId = adapter; get.header.id = id;
  if (DisplayConfigGetDeviceInfo(ref get) != 0) return null;
  int rec = Math.Abs(get.minScaleRel);
  Func<int, int> at = rel => { int i = Math.Max(0, Math.Min(Values.Length - 1, rec + rel)); return Values[i]; };
  return new[] { at(get.curScaleRel), at(get.minScaleRel), at(get.maxScaleRel), at(0) }; }

 // 0 = gravou; -1 = monitor não achado; -2 = escala fora da faixa do monitor; outro = o erro do Windows.
 public static int Set(string device, int percent) {
  LUID adapter; uint id;
  if (!Find(device, out adapter, out id)) return -1;
  var get = new DPI_GET();
  get.header.type = -3; get.header.size = (uint)Marshal.SizeOf(typeof(DPI_GET)); get.header.adapterId = adapter; get.header.id = id;
  if (DisplayConfigGetDeviceInfo(ref get) != 0) return -1;
  int rec = Math.Abs(get.minScaleRel);
  int index = Array.IndexOf(Values, percent);
  int rel = index - rec;
  if (index < 0 || rel < get.minScaleRel || rel > get.maxScaleRel) return -2;
  var set = new DPI_SET();
  set.header.type = -4; set.header.size = (uint)Marshal.SizeOf(typeof(DPI_SET)); set.header.adapterId = adapter; set.header.id = id;
  set.scaleRel = rel;
  return DisplayConfigSetDeviceInfo(ref set); }
}
"@
# Pixels físicos e a escala efetiva de cada tela, como o app (PerMonitorV2). Sem ele, as telas viriam em pixels lógicos:
# para antes de ler e de gravar (L.37, decisão 14 da auditoria de 2026-11-27).
$dpiProblem = [SetScaleQa]::MakePerMonitorV2()
if ($dpiProblem) { "o roteiro não ficou PerMonitorV2: $dpiProblem. Abortado (nada lido nem gravado)"; exit 7 }
$screens = @([System.Windows.Forms.Screen]::AllScreens | ForEach-Object {
    [pscustomobject]@{ Width = $_.Bounds.Width; Height = $_.Bounds.Height; Primary = $_.Primary; DeviceName = $_.DeviceName; X = $_.Bounds.X; Y = $_.Bounds.Y }
  })
"telas: " + (($screens | ForEach-Object { "$($_.DeviceName) $($_.Width)x$($_.Height) em ($($_.X),$($_.Y)) a $([SetScaleQa]::PercentAt($_.X + 1, $_.Y + 1))%$(if ($_.Primary) { ' principal' })" }) -join "; ")
$why = Refusal $screens $Monitor $Scale
if ($why) { "RECUSADO: $why"; exit 2 }
$target = Pick $screens
$before = [SetScaleQa]::Get($target.DeviceName)
if (-not $before) { "$($target.DeviceName): não achado na configuração de vídeo do Windows (nada mudou)"; exit 3 }
$effective = [SetScaleQa]::PercentAt($target.X + 1, $target.Y + 1)
"antes: $($target.DeviceName) $($target.Width)x$($target.Height) a $($before[0])% (efetiva $effective%; o Windows aceita de $($before[1]) a $($before[2])%, recomendada $($before[3])%)"
if ($before[0] -eq $Scale -and $effective -eq $Scale) { "já está a $Scale%: nada mudou"; exit 0 }
if ($WhatIf) { "-WhatIf: mudaria $($target.DeviceName) de $($before[0])% para $Scale% (nada mudou)"; exit 0 }
$code = [SetScaleQa]::Set($target.DeviceName, $Scale)
if ($code -ne 0) {
  $what = switch ($code) { -1 { "monitor não achado" } -2 { "$Scale% fora da faixa do monitor ($($before[1]) a $($before[2])%)" } default { "erro $code do Windows" } }
  "o Windows recusou a escala: $what (nada mudou)"; exit 4
}
# Confere lendo de novo: a escala efetiva da tela (a que o app lê) tem de chegar à pedida em poucos segundos.
$after = 0
for ($i = 0; $i -lt 20; $i++) {
  Start-Sleep -Milliseconds 250
  $after = [SetScaleQa]::PercentAt($target.X + 1, $target.Y + 1)
  if ($after -eq $Scale) { break }
}
$read = [SetScaleQa]::Get($target.DeviceName)
"depois: $($target.DeviceName) a $(if ($read) { "$($read[0])%" } else { '?' }) (efetiva $after%)"
if ($after -ne $Scale) {
  "a escala lida depois ($after%) não é a pedida ($Scale%): o Windows pode estar pedindo para sair da conta. PARE e avise; não saia da conta nem reinicie por este roteiro."
  exit 5
}
"feito: $($target.DeviceName) a $Scale%"
exit 0
