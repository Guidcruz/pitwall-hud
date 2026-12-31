param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [string]$Config = "Debug")
# Abertura do app com os arquivos de dados em situações ruins (docs/11 §Desconexão e falhas): JSON corrompido,
# arquivo preso por outro programa, settings.json que é uma pasta, pasta de dados inacessível. Cada caso numa pasta
# temporária, com o sufixo -sim (nunca a memória do jogo) e o servidor desligado. Nos casos C e E o app tem de mostrar
# a caixa de aviso e fechar (startup-failure.ps1 confere a saída em detalhe).
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
# Compila o app no -Config antes de abrir (L.37, decisão 1 da auditoria de 2026-11-27): um build velho testa outra coisa.
"compilando o app ($Config)..."
foreach ($project in @("src\PitWall.App\PitWall.App.csproj")) {
  $build = & dotnet build (Join-Path $Root $project) -c $Config --nologo -v q 2>&1
  if ($LASTEXITCODE -ne 0) { $build | Select-Object -Last 20; "build falhou: abortado"; "RESULTADO: FALHOU (build)"; return }
}
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
$appExe = Join-Path $Root "src\PitWall.App\bin\$Config\net10.0-windows\PitWallHUD.exe"
$utf8 = New-Object System.Text.UTF8Encoding($false)

function NewData() { $d = Join-Path $env:TEMP ("pitwall-rob-" + [Guid]::NewGuid().ToString("N")); New-Item -ItemType Directory -Force (Join-Path $d "profiles") | Out-Null; $d }
function Windows($p) {
  $AE::RootElement.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $p.Id))) |
    ForEach-Object { "[$($_.Current.Name)]" + $(if ($_.Current.ClassName -eq "#32770") { " (caixa de aviso)" }) }
}
function Run([string]$label, [string]$data, [scriptblock]$setup, [scriptblock]$check) {
  "== $label"
  & $setup
  $env:PITWALL_SDK_SUFFIX = "-sim"; $env:PITWALL_DATA_DIR = $data
  # porta morta: nenhum envio chega à produção, e nenhuma procura de atualização ao repositório público
  $env:PITWALL_UPDATE_URL = "http://127.0.0.1:1/releases"
  $p = Start-Process $appExe -PassThru
  Remove-Item Env:\PITWALL_SDK_SUFFIX, Env:\PITWALL_DATA_DIR, Env:\PITWALL_UPDATE_URL
  Start-Sleep -Seconds 9
  $p.Refresh()
  if ($p.HasExited) { "  processo: saiu com código $($p.ExitCode)" }
  else { "  processo: vivo · janelas: $((Windows $p) -join ' ')" }
  & $check
  if (Test-Path -LiteralPath $data) {
    Get-ChildItem (Join-Path $data "logs") -Filter *.log -ErrorAction SilentlyContinue | ForEach-Object {
      Get-Content $_.FullName -Encoding UTF8 | Select-String '\[ERR\]|\[FTL\]|\[WRN\]' | Select-Object -First 4 | ForEach-Object { "  log: " + ($_.Line -replace '^\S+ \S+ ', '').Substring(0, [Math]::Min(170, ($_.Line -replace '^\S+ \S+ ', '').Length)) }
    }
  }
  if (-not $p.HasExited) { $p.Kill(); $p.WaitForExit(5000) | Out-Null }
  Start-Sleep -Milliseconds 500
}

# A. settings.json corrompido
$d = NewData
Run "settings.json corrompido" $d { [IO.File]::WriteAllText((Join-Path $d "settings.json"), "{ isso nao e json", $utf8) } {
  "  settings.json.bad criado: $(Test-Path (Join-Path $d 'settings.json.bad'))"
}
Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue

# B. perfil corrompido (o ativo)
$d = NewData
Run "perfil ativo corrompido" $d {
  [IO.File]::WriteAllText((Join-Path $d "settings.json"), '{ "schemaVersion": 2, "onboardingDone": true, "activeProfile": "Padrão" }', $utf8)
  [IO.File]::WriteAllText((Join-Path $d "profiles\Padrão.json"), "{{{ quebrado", $utf8)
} {
  "  Padrão.json.bad criado: $(Test-Path (Join-Path $d 'profiles\Padrão.json.bad'))"
  "  Padrão.json regravado válido: $(try { (Get-Content (Join-Path $d 'profiles\Padrão.json') -Raw | ConvertFrom-Json).name } catch { 'NÃO' })"
}
Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue

# C. settings.json preso por outro programa (como um antivírus ou o OneDrive): aviso e saída
$d = NewData
[IO.File]::WriteAllText((Join-Path $d "settings.json"), '{ "schemaVersion": 2, "onboardingDone": true }', $utf8)
$lock = [IO.File]::Open((Join-Path $d "settings.json"), 'Open', 'ReadWrite', 'None')
Run "settings.json preso (sem compartilhamento)" $d { } { }
$lock.Dispose()
Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue

# D. settings.json é uma pasta (não dá para ler nem gravar)
$d = NewData
Run "settings.json é uma pasta" $d { New-Item -ItemType Directory -Force (Join-Path $d "settings.json") | Out-Null } { }
Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue

# E. pasta de dados inexistente numa unidade que não existe: aviso e saída
Run "pasta de dados em unidade inexistente" "Q:\nao-existe\PitWallHUD" { } { }
