param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [string]$S = (Join-Path $env:TEMP "pitwall-qa-shots"), [string]$Config = "Debug", [string]$Data = "")
# settings.json preso por outro programa na abertura (ou -Data numa pasta inacessível): o app tem de avisar e fechar.
# Fotografa a caixa de aviso, fecha com WM_CLOSE (o UI Automation não enxerga o OK de uma MessageBox e WM_COMMAND
# não a fecha) e confere que o processo saiu com código 1.
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
# A pasta de dados real é recusada em qualquer parâmetro (regra 9), pelo caminho já resolvido: -Data é a pasta de dados
# que o app abre.
$realData = @(
  [IO.Path]::Combine([Environment]::GetFolderPath("MyDocuments"), "PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "OneDrive\Documentos\PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "OneDrive\Documents\PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "Documents\PitWallHUD")
) | Where-Object { $_ -and [IO.Path]::IsPathRooted($_) } | ForEach-Object { [IO.Path]::GetFullPath($_).TrimEnd('\') }
# O caminho como o PowerShell o entende: um relativo vale a partir da pasta atual do PowerShell (a do Resolve-Path), e
# não da pasta do processo, que o [IO.Path]::GetFullPath usaria; serve também para um caminho que ainda não existe (o
# caso "nodir"). Num drive que o PowerShell não conhece, um caminho absoluto ainda é resolvido; o resto devolve nulo.
# Depois, o [IO.Path]::GetFullPath normaliza como o Windows ao criar a pasta: tira o ponto e o espaço do fim
# (…\PitWallHUD. e …\PitWallHUD com um espaço no fim são a pasta real).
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
foreach ($given in @($Root, $S, $Data)) {
  if (IsRealData $given) { "pasta de dados real (ou caminho que não dá para resolver): abortado ($given)"; return }
}
# Compila o app no -Config antes de abrir (L.37, decisão 1 da auditoria de 2026-11-27): um build velho testa outra coisa.
"compilando o app ($Config)..."
foreach ($project in @("src\PitWall.App\PitWall.App.csproj")) {
  $build = & dotnet build (Join-Path $Root $project) -c $Config --nologo -v q 2>&1
  if ($LASTEXITCODE -ne 0) { $build | Select-Object -Last 20; "build falhou: abortado"; "RESULTADO: FALHOU (build)"; return }
}
New-Item -ItemType Directory -Force $S | Out-Null
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Z30 {
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
 [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; } }
"@
[Z30]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
$lock = $null
# A pasta de dados do app: a de -Data (já resolvida, a mesma que foi conferida acima) ou, sem ela, uma temporária nova
# com o settings.json preso. Outro nome, e não o próprio $Data reatribuído: o dry-check.ps1 acusa variável com o nome
# de um parâmetro.
$dataDir = if ($Data) { FullPath $Data } else { "" }
if ($Data -eq "") {
  $dataDir = Join-Path $env:TEMP ("pitwall-lock-" + [Guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Force $dataDir | Out-Null
  [IO.File]::WriteAllText((Join-Path $dataDir "settings.json"), '{ "schemaVersion": 2, "onboardingDone": true }', (New-Object System.Text.UTF8Encoding($false)))
  $lock = [IO.File]::Open((Join-Path $dataDir "settings.json"), 'Open', 'ReadWrite', 'None')
  $tag = "locked"
} else { $tag = "nodir" }
$env:PITWALL_SDK_SUFFIX = "-sim"; $env:PITWALL_DATA_DIR = $dataDir; $env:PITWALL_UPDATE_URL = "http://127.0.0.1:1/releases"
$t0 = Get-Date
$p = Start-Process (Join-Path $Root "src\PitWall.App\bin\$Config\net10.0-windows\PitWallHUD.exe") -PassThru
Remove-Item Env:\PITWALL_SDK_SUFFIX, Env:\PITWALL_DATA_DIR, Env:\PITWALL_UPDATE_URL
try {
  Start-Sleep -Seconds 8
  $p.Refresh()
  "processo vivo após 8 s: $(-not $p.HasExited)"
  $n = 0; $box = $null
  foreach ($w in $AE::RootElement.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $p.Id)))) {
    $h = [IntPtr]$w.Current.NativeWindowHandle
    $r = New-Object Z30+RECT; [Z30]::GetWindowRect($h, [ref]$r) | Out-Null
    "janela: [$($w.Current.Name)] classe=$($w.Current.ClassName) visível=$([Z30]::IsWindowVisible($h)) $($r.R - $r.L)x$($r.B - $r.T) em ($($r.L),$($r.T))"
    if ($r.R - $r.L -gt 20 -and $r.L -gt -10000) {
      $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T); $g = [System.Drawing.Graphics]::FromImage($bmp)
      $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $bmp.Save("$S\$tag-$n.png"); $n++
    }
    if ($w.Current.ClassName -eq "#32770") { $box = $h }
  }
  "janelas fotografadas: $n (em $S)"
  if ($box) {
    [Z30]::PostMessage($box, 0x0010, [IntPtr]0, [IntPtr]0) | Out-Null  # WM_CLOSE
    Start-Sleep -Milliseconds 1500
    "caixa fechou: $(-not [Z30]::IsWindow($box))"
    $exited = $p.WaitForExit(10000)
    "saiu depois do OK: $exited · código: $(if ($exited) { $p.ExitCode } else { '-' }) · após $([int]((Get-Date) - $t0).TotalSeconds) s"
  } else { "nenhuma caixa de aviso encontrada" }
  if (Test-Path -LiteralPath $dataDir) { "--- log:"; Get-ChildItem (Join-Path $dataDir "logs") -Filter *.log -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName -Encoding UTF8 | Select-String "FTL|INF" | Select-Object -Last 4 } } else { "--- sem pasta de dados, sem log (esperado)" }
}
finally {
  if (-not $p.HasExited) { "AINDA VIVO: matando"; $p.Kill(); $p.WaitForExit(5000) | Out-Null }
  if ($lock) { $lock.Dispose(); Start-Sleep -Milliseconds 500; Remove-Item -Recurse -Force $dataDir -ErrorAction SilentlyContinue }
}
