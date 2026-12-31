param([Parameter(Mandatory)][string]$Out, [int]$Interval = 20, [int]$MaxMinutes = 300, [int]$StatusEvery = 15, [int]$ClosedGraceMin = 10, [string]$Data = "",
  [string]$GameProcess = "iRacingSim64DX11", [int]$AppWaitMin = 5)
# -Data <pasta de teste do race-launch.ps1> (decisão do Guilherme de 2026-11-28: a meta da regra 6 vale sem gravação):
# cada linha diz se já há gravação (coluna "gravando": um .pwrec em <pasta>\recordings criado depois que este roteiro
# começou; uma gravação antiga numa pasta reaproveitada não conta), e o fim dá as médias do trecho sem gravação, com
# PASSOU/FALHOU contra a regra 6 (CPU média < 10 % de um núcleo, memória privada média < 80 MB), e as do trecho com
# gravação, à parte e sem meta. As médias dos trechos deixam de fora os primeiros 20 s do app (o aquecimento, como o
# perf.ps1); as linhas continuam no uso.csv. Só lista a pasta; recusa a pasta de dados real.
# -GameProcess: o processo do jogo (padrão o iRacing). Só o roteiro de teste do -RecordAfter (record-after.ps1) passa
# "SdkSimulator", para conferir sem o jogo.
# Corrida de conferência: com o simulador do iRacing aberto, fotografa a janela do jogo a cada $Interval s (JPEG) e
# anota CPU e memória do PitWall HUD e do jogo em uso.csv. Só lê a tela: não clica, não muda o foco. Fechar o jogo
# no meio (teste de reconexão) não encerra: termina quando o app fecha ou depois de $ClosedGraceMin min com o jogo
# fechado. O jogo precisa estar em janela sem bordas (em tela cheia exclusiva o print sai preto).
# CPU em duas medidas: app_cpu_pct e jogo_cpu_pct em % de todos os núcleos (como o Gerenciador de Tarefas) e
# app_cpu_nucleo_pct em % de um núcleo (app_cpu_pct × núcleos lógicos), a medida da meta da regra 6 (L.2).
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Z32 {
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; } }
"@
[Z32]::SetProcessDPIAware() | Out-Null
New-Item -ItemType Directory -Force $Out | Out-Null
$csv = Join-Path $Out "uso.csv"
$recDir = ""
if ($Data) {
  $dataDir = $null
  try { $dataDir = [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Data)).TrimEnd('\') } catch { }
  if (-not $dataDir) { "recusado: não deu para resolver a pasta -Data ($Data)"; return }
  $real = @((Join-Path ([Environment]::GetFolderPath("MyDocuments")) "PitWallHUD"), (Join-Path $env:USERPROFILE "Documents\PitWallHUD"),
    (Join-Path $env:USERPROFILE "OneDrive\Documentos\PitWallHUD"), (Join-Path $env:USERPROFILE "OneDrive\Documents\PitWallHUD"))
  if ($env:OneDrive) { $real += (Join-Path $env:OneDrive "Documentos\PitWallHUD"), (Join-Path $env:OneDrive "Documents\PitWallHUD") }
  foreach ($r in $real) {
    $r = [IO.Path]::GetFullPath($r).TrimEnd('\')
    if ($dataDir -ieq $r -or $dataDir.StartsWith($r + '\', [StringComparison]::OrdinalIgnoreCase)) { "recusado: $dataDir é a pasta de dados real"; return }
  }
  $recDir = Join-Path $dataDir "recordings"
}
# As médias de cada trecho (sem e com gravação), em % de um núcleo e em MB de memória privada.
$stretch = @{}
foreach ($k in @("sem", "com")) { $stretch[$k] = @{ Core = 0.0; CoreN = 0; CoreMax = 0.0; Priv = 0.0; PrivN = 0; PrivMax = 0 } }
function Stretch-Line([string]$key) {
  $s = $stretch[$key]
  if ($s.CoreN -eq 0 -and $s.PrivN -eq 0) { return "$key gravação: nenhuma amostra" }
  $coreAvg = if ($s.CoreN) { $s.Core / $s.CoreN } else { 0 }; $privAvg = if ($s.PrivN) { $s.Priv / $s.PrivN } else { 0 }
  $line = "{0} gravação: CPU média {1:0.00}% de um núcleo (máx {2:0.00}%) · memória privada média {3:0} MB (máx {4} MB) · {5} amostras, sem os primeiros $warmupSec s do app" -f $key, $coreAvg, $s.CoreMax, $privAvg, $s.PrivMax, $s.CoreN
  if ($key -eq "sem") {
    $line += " · regra 6: CPU $(if ($coreAvg -lt 10) { 'PASSOU' } else { 'FALHOU' }), memória $(if ($privAvg -lt 80) { 'PASSOU' } else { 'FALHOU' })"
    # O painel de diagnóstico fica aberto (minimizado) até o race-launch.ps1 ligar a gravação: o app desse trecho é um
    # pouco mais pesado que o do usuário, e a folga na memória da L.35 no simulador era de 8 MB.
    $line += " · o trecho sem gravação tem o painel de diagnóstico aberto e minimizado: um pouco mais pesado que o app do usuário; um FALHOU por pouco na memória se compara com o perf.ps1 sem -Record antes de concluir"
  }
  else { $line += " · sem meta (a gravação é ferramenta de diagnóstico, desligada para o usuário)" }
  $line
}
$header = "hora;app_cpu_pct;app_cpu_nucleo_pct;app_ws_mb;app_private_mb;jogo_cpu_pct;arquivo;gravando"
# Um uso.csv de antes da coluna nova continua como está; as linhas novas vão para outro arquivo.
if ((Test-Path $csv) -and (Get-Content $csv -TotalCount 1 -Encoding UTF8) -ne $header) { $csv = Join-Path $Out ("uso-" + (Get-Date -Format HHmmss) + ".csv") }
if (-not (Test-Path $csv)) { $header | Out-File $csv -Encoding utf8 }
$jpeg = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq "image/jpeg" }
$quality = New-Object System.Drawing.Imaging.EncoderParameters 1
$quality.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality, [long]85)
$cores = [Environment]::ProcessorCount
$start = Get-Date; $seen = $false; $closedSince = $null; $last = @{}; $n = 0; $samples = 0
# O aquecimento do app, fora das médias dos trechos (o perf.ps1 espera os mesmos 20 s antes da primeira amostra).
$warmupSec = 20
$coreSum = 0.0; $cpuCount = 0; $ramMax = 0; $coreMax = 0.0
# O app pode abrir depois deste roteiro (o race-launch.ps1 compila antes, uns 70 s, e o jogo carrega): até ele aparecer,
# a ausência é espera, e não "fechou" (teste na tela de 2026-11-28, no 8b116d8: saía com 0 amostras). O "fechou" só vale
# depois de o app ter sido visto aberto; passado o prazo -AppWaitMin, sai com aviso e sem veredito.
$appSeen = $false; $appWaitSaid = $false; $noApp = $false
"$(Get-Date -Format HH:mm:ss) aguardando o simulador"
while (((Get-Date) - $start).TotalMinutes -lt $MaxMinutes) {
  $app = Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue | Select-Object -First 1
  if ($app) {
    if (-not $appSeen) { $appSeen = $true; "$(Get-Date -Format HH:mm:ss) PitWall HUD aberto (pid $($app.Id))" }
  }
  elseif ($appSeen) { "$(Get-Date -Format HH:mm:ss) o PitWall HUD fechou: fim"; break }
  else {
    if (-not $appWaitSaid) { $appWaitSaid = $true; "$(Get-Date -Format HH:mm:ss) aguardando o PitWall HUD (até $AppWaitMin min)" }
    if (((Get-Date) - $start).TotalMinutes -ge $AppWaitMin) { "$(Get-Date -Format HH:mm:ss) aviso: o PitWall HUD não abriu em $AppWaitMin min: fim, sem veredito"; $noApp = $true; break }
    Start-Sleep -Seconds 5; continue
  }
  $sim = Get-Process -Name $GameProcess -ErrorAction SilentlyContinue | Select-Object -First 1
  if (-not $sim) {
    if ($seen) {
      if (-not $closedSince) { $closedSince = Get-Date; "$(Get-Date -Format HH:mm:ss) simulador fechou (espero até $ClosedGraceMin min)" }
      elseif (((Get-Date) - $closedSince).TotalMinutes -ge $ClosedGraceMin) { "$(Get-Date -Format HH:mm:ss) simulador fechado há $ClosedGraceMin min: fim"; break }
    }
    Start-Sleep -Seconds 5; continue
  }
  if ($closedSince) { "$(Get-Date -Format HH:mm:ss) simulador aberto de novo"; $closedSince = $null }
  if (-not $seen) { $seen = $true; "$(Get-Date -Format HH:mm:ss) simulador aberto" }
  $now = Get-Date; $row = @{}; $core = @{}
  foreach ($p in @(@("app", $app), @("jogo", $sim))) {
    $name = $p[0]; $proc = $p[1]
    $core[$name] = $null
    if (-not $proc) { $row[$name] = ""; continue }
    $cpu = $proc.TotalProcessorTime.TotalSeconds
    if ($last.ContainsKey($name) -and $last[$name].Id -eq $proc.Id) {
      $dt = ($now - $last[$name].T).TotalSeconds
      # % de um núcleo sem arredondar; as duas medidas só são arredondadas na saída.
      $core[$name] = 100 * ($cpu - $last[$name].Cpu) / $dt
      $row[$name] = [Math]::Round($core[$name] / $cores, 2)
    } else { $row[$name] = "" }
    $last[$name] = @{ T = $now; Cpu = $cpu; Id = $proc.Id }
  }
  $file = ""
  $h = $sim.MainWindowHandle
  if ($h -ne [IntPtr]::Zero -and -not [Z32]::IsIconic($h)) {
    $r = New-Object Z32+RECT; [Z32]::GetWindowRect($h, [ref]$r) | Out-Null
    $w = $r.R - $r.L; $hh = $r.B - $r.T
    if ($w -gt 200 -and $hh -gt 200) {
      try {
        $bmp = New-Object System.Drawing.Bitmap $w, $hh
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
        $file = "shot-" + $now.ToString("HHmmss") + ".jpg"
        $bmp.Save((Join-Path $Out $file), $jpeg, $quality)
        $g.Dispose(); $bmp.Dispose(); $n++
        if ($n -eq 1) { "$(Get-Date -Format HH:mm:ss) primeiro print: $file ($w x $hh)" }
      } catch { $file = "erro: $($_.Exception.Message)" }
    }
  }
  $ws = if ($app) { [Math]::Round($app.WorkingSet64 / 1MB) } else { "" }
  $priv = ""
  if ($app) {
    try { $priv = [Math]::Round((Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Filter "IDProcess=$($app.Id)").WorkingSetPrivate / 1MB) } catch { }
  }
  $appCore = if ($null -ne $core['app']) { [Math]::Round($core['app'], 2) } else { "" }
  # Já há gravação? Um .pwrec na pasta de teste (com -Data) criado depois que este roteiro começou: uma gravação antiga
  # numa pasta reaproveitada não estraga a medição da S1. Sem -Data, a coluna fica vazia.
  $recording = ""
  if ($recDir) { $recording = if (@(Get-ChildItem -LiteralPath $recDir -Filter *.pwrec -ErrorAction SilentlyContinue | Where-Object { $_.CreationTime -ge $start }).Count -gt 0) { 1 } else { 0 } }
  # Os primeiros $warmupSec s do app ficam fora das médias dos trechos.
  $warm = $false
  if ($app) { try { $warm = ($now - $app.StartTime).TotalSeconds -ge $warmupSec } catch { $warm = $true } }
  "$($now.ToString('HH:mm:ss'));$($row['app']);$appCore;$ws;$priv;$($row['jogo']);$file;$recording" | Out-File $csv -Append -Encoding utf8
  if ($null -ne $core['app']) { $coreSum += $core['app']; $cpuCount++; if ($core['app'] -gt $coreMax) { $coreMax = $core['app'] } }
  if ($priv -ne "" -and $priv -gt $ramMax) { $ramMax = $priv }
  if ($recDir -and $warm) {
    $s = $stretch[$(if ($recording -eq 1) { "com" } else { "sem" })]
    if ($null -ne $core['app']) { $s.Core += $core['app']; $s.CoreN += 1; if ($core['app'] -gt $s.CoreMax) { $s.CoreMax = $core['app'] } }
    if ($priv -ne "") { $s.Priv += $priv; $s.PrivN += 1; if ($priv -gt $s.PrivMax) { $s.PrivMax = $priv } }
  }
  $samples++
  if ($samples % $StatusEvery -eq 0) {
    $avgCore = if ($cpuCount) { $coreSum / $cpuCount } else { 0 }
    "$(Get-Date -Format HH:mm:ss) status: $n prints · app agora $($row['app'])% CPU ($appCore% de um núcleo), $priv MB · média $([Math]::Round($avgCore / $cores, 2))% ($([Math]::Round($avgCore, 2))% de um núcleo) · máx $ramMax MB · jogo $($row['jogo'])% · último $file$(if ($recDir) { " · gravando: $recording" })"
    if ($recDir) { "  " + (Stretch-Line "sem") }
  }
  Start-Sleep -Seconds $Interval
}
$avgCore = if ($cpuCount) { $coreSum / $cpuCount } else { 0 }
"$(Get-Date -Format HH:mm:ss) fim: $n prints · CPU média do app $([Math]::Round($avgCore / $cores, 2))% de todos os núcleos ($([Math]::Round($avgCore, 2))% de um núcleo; máx $([Math]::Round($coreMax, 2))% de um núcleo) · memória privada máx $ramMax MB"
if ($noApp) { "sem veredito: o PitWall HUD não abriu" }
elseif ($recDir) { Stretch-Line "sem"; Stretch-Line "com" }
