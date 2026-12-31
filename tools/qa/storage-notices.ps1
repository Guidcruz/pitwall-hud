param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [string]$S = (Join-Path $env:TEMP "pitwall-qa-shots"), [string]$Config = "Debug", [string]$Case = "all")
# L.29 na tela (decisões 2 e 5 da auditoria de 23/11), um app por caso, -Case (padrão all):
#  newer     settings.json e perfis de uma versão mais nova (esquema 99): a faixa "Algumas configurações foram salvas por
#            uma versão mais nova…" com os nomes dos arquivos; nenhum arquivo muda nem vira .bad.
#  locked    o perfil ativo preso por outro programa (só leitura compartilhada) na abertura: o app abre (antes fechava com
#            o aviso de falha), mostra a faixa "Não deu para salvar as configurações…" sem caixa modal e o log registra.
#  migration settings.json v1 e perfil v4: as cópias como estavam em backups\antes-da-migracao.
# Pasta de dados temporária nova por caso (apagada no fim), atualizações na porta 1, -sim. Não usa o mouse nem o
# teclado: lê a janela pelo UI Automation e fotografa a janela principal em -S. Não clica em nada.
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
$realData = @(
  [IO.Path]::Combine([Environment]::GetFolderPath("MyDocuments"), "PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "OneDrive\Documentos\PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "Documents\PitWallHUD")
) | Where-Object { $_ } | ForEach-Object { [IO.Path]::GetFullPath($_).TrimEnd('\') }
foreach ($given in @($Root, $S)) {
  $full = [IO.Path]::GetFullPath($given).TrimEnd('\') + "\"
  foreach ($real in $realData) { if ($full.StartsWith($real + "\", [StringComparison]::OrdinalIgnoreCase)) { "pasta de dados real: abortado ($given)"; return } }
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
public static class Z29 {
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; } }
"@
[Z29]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
$appExe = Join-Path $Root "src\PitWall.App\bin\$Config\net10.0-windows\PitWallHUD.exe"
$utf8 = New-Object System.Text.UTF8Encoding($false)
$script:failures = 0
# A versão atual do perfil (o OverlayPacksTests confere que bate com o código); a antiga e a mais nova, de propósito.
$profileSchema = 5
$oldProfileSchema = 4
$newerSchema = 99

function Check([string]$what, [bool]$ok) {
  if (-not $ok) { $script:failures++ }
  "  $(if ($ok) { 'PASSOU' } else { 'FALHOU' }): $what"
}
function NewData() {
  $d = Join-Path $env:TEMP ("pitwall-storage-" + [Guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Force (Join-Path $d "profiles") | Out-Null
  $d
}
function WriteFile([string]$path, [string]$text) { [IO.File]::WriteAllText($path, $text, $utf8) }
function Hash([string]$path) { (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }
function StartApp([string]$data) {
  $env:PITWALL_SDK_SUFFIX = "-sim"; $env:PITWALL_DATA_DIR = $data
  $env:PITWALL_UPDATE_URL = "http://127.0.0.1:1/releases"
  $proc = Start-Process $appExe -PassThru
  Remove-Item Env:\PITWALL_SDK_SUFFIX, Env:\PITWALL_DATA_DIR, Env:\PITWALL_UPDATE_URL
  Start-Sleep -Seconds 9
  $proc.Refresh()
  $proc
}
# A janela principal do processo (a do título "PitWall HUD"), ou nulo; e se há uma caixa de aviso (#32770) aberta.
function MainWindow($proc) {
  $all = @($AE::RootElement.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $proc.Id))))
  [pscustomobject]@{
    Window = ($all | Where-Object { $_.Current.ClassName -ne "#32770" -and $_.Current.Name -like "PitWall HUD*" } | Select-Object -First 1)
    HasBox = [bool]($all | Where-Object { $_.Current.ClassName -eq "#32770" })
  }
}
# A faixa pelo AutomationId; uma faixa recolhida não está na árvore do UI Automation. Devolve os textos dela.
function Banner($window, [string]$id) {
  # Os AutomationId ficam nos textos da faixa: "<id>" (o texto principal), "<id>Note" e, na da versão mais nova,
  # "<id>Files". A Border em volta não entra na árvore do UI Automation (teste na tela de 24/11).
  if (-not $window) { return $null }
  $texts = @(foreach ($part in @($id, "${id}Note", "${id}Files")) {
    $found = $window.FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $part)))
    if ($found) { $found.Current.Name }
  })
  if ($texts.Count -eq 0) { return $null }
  $texts
}
function Shot($window, [string]$name) {
  if (-not $window) { "  (sem janela para a foto)"; return }
  $r = New-Object Z29+RECT; [Z29]::GetWindowRect([IntPtr]$window.Current.NativeWindowHandle, [ref]$r) | Out-Null
  if ($r.R - $r.L -lt 20) { "  (janela fora da tela: sem foto)"; return }
  $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T); $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $bmp.Save((Join-Path $S "$name.png")); $g.Dispose(); $bmp.Dispose()
  "  foto: $(Join-Path $S "$name.png")"
}
function LogLines([string]$data, [string]$pattern) {
  @(Get-ChildItem (Join-Path $data "logs") -Filter *.log -ErrorAction SilentlyContinue | ForEach-Object {
    Get-Content $_.FullName -Encoding UTF8 | Select-String $pattern | ForEach-Object { $_.Line } })
}
function StopApp($proc) { if (-not $proc.HasExited) { $proc.Kill(); $proc.WaitForExit(5000) | Out-Null }; Start-Sleep -Milliseconds 500 }

function CaseNewer() {
  "== newer: settings.json e perfis de uma versão mais nova"
  $d = NewData
  try {
    $files = @{
      "settings.json" = '{ "schemaVersion": ' + $newerSchema + ', "onboardingDone": true, "activeProfile": "Padrão", "campoDoFuturo": 1 }'
      "profiles\Padrão.json" = '{ "schemaVersion": ' + $newerSchema + ', "name": "Padrão", "campoDoFuturo": 1 }'
      # Um valor que esta versão não entende: antes da L.29 virava .bad e um perfil novo ia por cima.
      "profiles\Futuro.json" = '{ "schemaVersion": ' + $newerSchema + ', "name": "Futuro", "radar": { "appear": "ModoDoFuturo" } }'
    }
    $before = @{}
    foreach ($f in $files.Keys) { WriteFile (Join-Path $d $f) $files[$f]; $before[$f] = Hash (Join-Path $d $f) }
    $p = StartApp $d
    Check "o app abriu" (-not $p.HasExited)
    $m = MainWindow $p
    Check "sem caixa de aviso" (-not $m.HasBox)
    $texts = Banner $m.Window "NewerVersionNotice"
    Check "faixa da versão mais nova na janela" ($null -ne $texts)
    if ($texts) { $texts | ForEach-Object { "    texto: $_" } }
    Shot $m.Window "storage-newer"
    foreach ($f in $files.Keys) { Check "$f igual ao de antes (com o app aberto)" ((Hash (Join-Path $d $f)) -eq $before[$f]) }
    StopApp $p
    foreach ($f in $files.Keys) {
      Check "$f igual ao de antes (depois de fechar)" ((Hash (Join-Path $d $f)) -eq $before[$f])
      Check "sem $f.bad" (-not (Test-Path -LiteralPath (Join-Path $d "$f.bad")))
    }
    LogLines $d "versão mais nova" | Select-Object -First 4 | ForEach-Object { "    log: $_" }
  }
  finally { Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue }
}

function CaseLocked() {
  "== locked: perfil ativo preso por outro programa na abertura"
  $d = NewData
  $lock = $null
  try {
    WriteFile (Join-Path $d "settings.json") '{ "schemaVersion": 2, "onboardingDone": true, "activeProfile": "Padrão" }'
    WriteFile (Join-Path $d "profiles\Padrão.json") ('{ "schemaVersion": ' + $profileSchema + ', "name": "Padrão" }')
    $before = Hash (Join-Path $d "profiles\Padrão.json")
    # Como um antivírus lendo: o app lê, mas não consegue trocar o arquivo.
    $lock = [IO.File]::Open((Join-Path $d "profiles\Padrão.json"), 'Open', 'Read', 'Read')
    $p = StartApp $d
    Check "o app abriu (antes da L.29, o aviso de falha fechava o app)" (-not $p.HasExited)
    $m = MainWindow $p
    Check "sem caixa de aviso" (-not $m.HasBox)
    $texts = Banner $m.Window "SaveFailedNotice"
    Check "faixa 'Não deu para salvar' na janela" ($null -ne $texts)
    if ($texts) { $texts | ForEach-Object { "    texto: $_" } }
    Shot $m.Window "storage-locked"
    $lock.Dispose(); $lock = $null
    Check "Padrão.json como estava" ((Hash (Join-Path $d "profiles\Padrão.json")) -eq $before)
    Check "sem Padrão.json.tmp sobrando" (-not (Test-Path -LiteralPath (Join-Path $d "profiles\Padrão.json.tmp")))
    $lines = LogLines $d "Não deu para gravar"
    Check "o log registrou a gravação que falhou" ($lines.Count -gt 0)
    $lines | Select-Object -First 2 | ForEach-Object { "    log: $_" }
    "  passo manual: com o app aberto e o arquivo já solto, mude uma opção qualquer: a faixa some sozinha."
    StopApp $p
  }
  finally {
    if ($lock) { $lock.Dispose() }
    Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue
  }
}

function CaseMigration() {
  "== migration: settings.json v1 e perfil v4"
  $d = NewData
  try {
    $settingsJson = '{ "schemaVersion": 1, "activeProfile": "Padrão" }'
    $profileJson = '{ "schemaVersion": ' + $oldProfileSchema + ', "name": "Padrão" }'
    WriteFile (Join-Path $d "settings.json") $settingsJson
    WriteFile (Join-Path $d "profiles\Padrão.json") $profileJson
    $p = StartApp $d
    Check "o app abriu" (-not $p.HasExited)
    $m = MainWindow $p
    Check "sem faixa de gravação" (($null -eq (Banner $m.Window "SaveFailedNotice")) -and ($null -eq (Banner $m.Window "NewerVersionNotice")))
    StopApp $p
    $copies = Join-Path $d "backups\antes-da-migracao"
    $settingsCopy = Join-Path $copies "settings.v1.json"
    $profileCopy = Join-Path $copies "profiles\Padrão.v4.json"
    Check "cópia settings.v1.json" ((Test-Path -LiteralPath $settingsCopy) -and ([IO.File]::ReadAllText($settingsCopy) -eq $settingsJson))
    Check "cópia profiles\Padrão.v4.json" ((Test-Path -LiteralPath $profileCopy) -and ([IO.File]::ReadAllText($profileCopy) -eq $profileJson))
    $saved = try { (Get-Content -LiteralPath (Join-Path $d "profiles\Padrão.json") -Raw -Encoding UTF8 | ConvertFrom-Json).schemaVersion } catch { -1 }
    Check "Padrão.json regravado na versão $profileSchema (o último uso da abertura)" ($saved -eq $profileSchema)
    LogLines $d "antes da migração" | Select-Object -First 2 | ForEach-Object { "    log: $_" }
  }
  finally { Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue }
}

if (-not (Test-Path -LiteralPath $appExe)) { "app não encontrado: $appExe (compile antes)"; return }
switch ($Case) {
  "newer" { CaseNewer }
  "locked" { CaseLocked }
  "migration" { CaseMigration }
  "all" { CaseNewer; CaseLocked; CaseMigration }
  default { "caso desconhecido: $Case (newer, locked, migration ou all)"; return }
}
""
if ($script:failures -eq 0) { "RESULTADO: PASSOU" } else { "RESULTADO: FALHOU ($($script:failures))" }
