param([string]$Prepare = "", [string]$Pack = "", [string]$Cleanup = "", [switch]$Inside, [ValidateSet("update", "auto")][string]$Part = "update",
  [switch]$Network, [string]$Commit = "HEAD", [string]$Root = "")
# Ensaio da atualização de ponta a ponta com o instalador de verdade, no Windows Sandbox (L.41; decisão 27 da auditoria
# de 27/11 e decisões do Guilherme de 28/11, docs/decisoes.md). Dois instaladores reais, 0.0.90 e 0.0.91 (abaixo de
# qualquer release: o app só pega versão maior), assinados com uma chave Ed25519 de TESTE gerada na hora, num worktree
# DESCARTÁVEL em que só a linha da pública de produção (InstallerKeys.ProductionText) vira a de teste. Esse worktree
# nunca é commitado nem enviado e sai no -Cleanup; a main e o build Release de verdade não mudam.
#
# No PC (não abre o app, não abre janela, não instala nada):
#   -Prepare <pasta>  pasta nova, fora do OneDrive, de repositórios e de %LOCALAPPDATA%\PitWallHUD*; cria nela o worktree
#                     descartável (repo\, em --detach no -Commit, padrão HEAD), gera a chave de teste (chaves\, pelo
#                     InstallerTool installer-keygen: a privada fica no arquivo e nunca aparece), troca a linha, confere
#                     com o installer-check e imprime os dois comandos do build\publish.ps1 para o Guilherme (o hook
#                     nega o publish aos agentes).
#   -Pack <pasta>     depois dos dois publish: confere os artefatos (SHA-256 e .sig com a pública de teste), monta
#                     entrada\ (os dois instaladores, os negativos, este roteiro e o Strings.resx) e escreve o
#                     ensaio.wsb (passos 1 a 5) e o ensaio-automatico.wsb (passo 6, opcional): entrada\ só leitura,
#                     saida\ gravável, <Networking>Disable</Networking>. -Network liga a rede no .wsb (plano B, só com
#                     decisão do Guilherme: a rede do Sandbox fica ligada, com as três variáveis e as atualizações no servidor do roteiro).
#   -Cleanup <pasta>  apaga o worktree descartável (git worktree remove, sem --force, e o registro) e a pasta do ensaio,
#                     só se ela tem a marca do -Prepare.
# Dentro do Sandbox (-Inside, pelo LogonCommand do .wsb; recusa fora do usuário do Sandbox, WDAGUtilityAccount):
#   servidor de releases falso em 127.0.0.1 (um TcpListener, como o do backup-profiles-updates.ps1), o app com
#   PITWALL_DATA_DIR=C:\ensaio\dados, PITWALL_UPDATE_URL=http://127.0.0.1:<porta>/releases
#   e PITWALL_SDK_SUFFIX=-sim. -Part update (padrão), os passos 1 a 5:
#     1 instala a 0.0.90 (/SILENT): ProductVersion e DisplayVersion 0.0.90, nada aberto pelo instalador;
#     2 abre o app com um perfil "Ensaio" ativo e opções fora do padrão gravados antes, fecha pelo X, guarda os hashes
#       dos dados (fora logs\ e cache\; o lastUsedUtc dos perfis fica de fora, o app o grava a cada abertura);
#     3 Sobre › Verificar atualizações › "versão 0.0.91 disponível" › Baixar e instalar › "pronta para instalar", com os
#       GETs do .sha256, do .sig e do .exe no servidor;
#     4 Instalar agora: o app fecha, o instalador roda e abre o app de novo; ProductVersion e DisplayVersion 0.0.91, o Sobre
#       com 0.0.91, a linha "PitWall HUD 0.0.91 iniciando" no log de C:\ensaio\dados\logs (o app reaberto pelo
#       instalador herdou as variáveis) e nada na pasta padrão; fechado, os mesmos hashes, todos os arquivos PitWall* na
#       0.0.91, a mesma lista de arquivos da 0.0.90, nada em cache\updates, nenhum [ERR] nem [FTL];
#     5 negativos com o instalador real da 0.0.91 servido como 0.0.92 (.sha256 trocado: ChecksumMismatch), 0.0.93
#       (.sig de outra chave de teste: BadSignature) e 0.0.94 (sem .sig: Unsigned); o app continua na 0.0.91.
#   -Part auto (opcional, o passo 6, num Sandbox novo pelo ensaio-automatico.wsb): sem PITWALL_DATA_DIR, na pasta padrão
#   do usuário do Sandbox, com "Atualizar automaticamente" ligado: o app acha a 0.0.91 sozinho (a 1ª procura é 1 min
#   depois de abrir), baixa, e ao fechar pelo X instala sem janelas e sem abrir de novo.
#   Um PASSOU ou FALHOU por passo em C:\ensaio\saida\resultado-<parte>.txt (no PC, <pasta>\saida\); no primeiro FALHOU,
#   para e registra. Fotos, o log do app, o do instalador e o que o servidor recebeu também vão para a saida.
#   Nunca clica em Ver novidades, Abrir a página de download, Atualizar automaticamente, Abrir pasta nem em nada com
#   Enviar, Ativar, Perdeu ou claim (lista negra); "Baixar e instalar" e "Instalar agora" só depois de conferir que todo
#   link da release é do servidor do roteiro.
# Rodar (no PC): powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\update-e2e.ps1 -Prepare "$env:TEMP\pw-ensaio-l41"
#   depois os dois publish que ele imprime, depois -Pack "$env:TEMP\pw-ensaio-l41", abrir o ensaio.wsb e, no fim,
#   -Cleanup "$env:TEMP\pw-ensaio-l41". Passo a passo no tools/qa/README.md (Ensaio da atualização).
$ErrorActionPreference = "Stop"
if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
# A versão atual do perfil (Profile.CurrentSchemaVersion; o OverlayPacksTests confere).
$profileSchema = 5
$OldVersion = "0.0.90"
$NewVersion = "0.0.91"
# Os negativos: o instalador real da 0.0.91 servido com outro número de versão (o app só baixa versão maior que a dele).
$NegativeCases = @(
  [ordered]@{ Version = "0.0.92"; Case = "sha-trocado"; Sig = "teste"; Expect = "ChecksumMismatch" },
  [ordered]@{ Version = "0.0.93"; Case = "outra-chave"; Sig = "outra"; Expect = "BadSignature" },
  [ordered]@{ Version = "0.0.94"; Case = "sem-sig"; Sig = ""; Expect = "Unsigned" }
)
$MarkerName = ".pw-ensaio-l41"
$SandboxUser = "WDAGUtilityAccount"
$InEntrada = "C:\ensaio\entrada"
$InSaida = "C:\ensaio\saida"
$InDados = "C:\ensaio\dados"
$DeadUrl = "http://127.0.0.1:1/"
$AppId = "{1D530446-65FE-4B10-990B-A0B4B02A5DE3}_is1"
$utf8 = New-Object System.Text.UTF8Encoding($false)
$utf8Bom = New-Object System.Text.UTF8Encoding($true)
function PreAbort([string]$why) { $why; "RESULTADO: FALHOU (pré-checagem: $why)" }

$modes = @(@($Prepare, $Pack, $Cleanup) | Where-Object { $_ }).Count + $(if ($Inside) { 1 } else { 0 })
if ($modes -ne 1) { PreAbort "use um só: -Prepare <pasta>, -Pack <pasta>, -Cleanup <pasta> ou -Inside (no Sandbox)"; return }

# =====================================================================================================================
# No PC
# =====================================================================================================================
$realData = @(
  [IO.Path]::Combine([Environment]::GetFolderPath("MyDocuments"), "PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "OneDrive\Documentos\PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "OneDrive\Documents\PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "Documents\PitWallHUD")
) | Where-Object { $_ -and [IO.Path]::IsPathRooted($_) } | ForEach-Object { [IO.Path]::GetFullPath($_).TrimEnd('\') }
function FullPath([string]$path) {
  $resolved = $null
  try { $resolved = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($path) }
  catch { try { if ([IO.Path]::IsPathRooted($path)) { $resolved = $path } } catch { } }
  if (-not $resolved) { return $null }
  try { return [IO.Path]::GetFullPath($resolved).TrimEnd('\') } catch { return $null }
}
function IsUnder([string]$full, [string]$parent) {
  if (-not $full -or -not $parent) { return $false }
  $p = [IO.Path]::GetFullPath($parent).TrimEnd('\') + "\"
  ($full.TrimEnd('\') + "\").StartsWith($p, [StringComparison]::OrdinalIgnoreCase)
}
# O motivo de a pasta do ensaio não servir, ou nulo. A chave de teste fica nela: o InstallerTool recusa OneDrive e
# repositório, e as pastas das chaves de verdade (%LOCALAPPDATA%\PitWallHUD-…) e a pasta de dados real ficam de fora.
function FolderProblem([string]$full) {
  if (-not $full) { return "caminho que não dá para resolver" }
  if (([regex]::Matches($full, '\\')).Count -lt 2) { return "pasta rasa demais ($full)" }
  foreach ($real in $realData) { if ((IsUnder $full $real) -or (IsUnder $real $full)) { return "pasta de dados real ($real)" } }
  if ($full -match '\\OneDrive') { return "dentro do OneDrive" }
  foreach ($od in @($env:OneDrive, $env:OneDriveConsumer, $env:OneDriveCommercial)) { if ($od -and (IsUnder $full $od)) { return "dentro do OneDrive" } }
  if ($env:LOCALAPPDATA -and ($full + "\").StartsWith((Join-Path $env:LOCALAPPDATA "PitWallHUD"), [StringComparison]::OrdinalIgnoreCase)) { return "dentro de %LOCALAPPDATA%\PitWallHUD* (pastas do app e das chaves de verdade)" }
  if (IsUnder $full (Join-Path $env:USERPROFILE "pw-wt")) { return "dentro de pw-wt (os worktrees das branches)" }
  if (IsUnder $full $Root) { return "dentro do repositório" }
  for ($d = New-Object IO.DirectoryInfo($full); $d; $d = $d.Parent) {
    if (Test-Path -LiteralPath (Join-Path $d.FullName ".git")) { return "dentro de um repositório git ($($d.FullName))" }
  }
  return $null
}
# A pasta de um -Pack ou -Cleanup: a do -Prepare, com a marca.
function EnsaioFolder([string]$given) {
  $full = FullPath $given
  $why = FolderProblem $full
  if ($why) { throw "pasta recusada: $why" }
  if (-not (Test-Path -LiteralPath (Join-Path $full $MarkerName) -PathType Leaf)) { throw "$full não tem a marca $MarkerName do -Prepare: não é a pasta de um ensaio" }
  $full
}
# Janela escondida e saída redirecionada; a saída volta para quem chamou (nunca uma chave privada: o InstallerTool só
# imprime o caminho dela e a pública).
function Run-Tool([string]$exe, [string[]]$argv, [string]$cwd = "") {
  $psi = New-Object System.Diagnostics.ProcessStartInfo $exe
  $psi.Arguments = ($argv | ForEach-Object { '"' + $_ + '"' }) -join ' '
  $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
  $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true
  $psi.StandardOutputEncoding = [Text.Encoding]::UTF8; $psi.StandardErrorEncoding = [Text.Encoding]::UTF8
  if ($cwd) { $psi.WorkingDirectory = $cwd }
  $proc = [Diagnostics.Process]::Start($psi)
  $errTask = $proc.StandardError.ReadToEndAsync()
  $out = $proc.StandardOutput.ReadToEnd()
  $proc.WaitForExit()
  [pscustomobject]@{ Code = $proc.ExitCode; Out = $out; Err = $errTask.Result }
}
function Sha256Of([string]$file) { (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant() }
function InstallerToolOf([string]$repo) { Join-Path $repo "tools\InstallerTool\bin\Release\net10.0\InstallerTool.exe" }
# git e dotnet também pelo Run-Tool: no PowerShell 5.1, o stderr de um programa vira erro com a saída redirecionada.
function Run-Git([string[]]$argv) { Run-Tool (Get-Command git -CommandType Application | Select-Object -First 1).Source $argv }
function Build-InstallerTool([string]$repo) {
  $r = Run-Tool (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source @("build", (Join-Path $repo "tools\InstallerTool\InstallerTool.csproj"), "-c", "Release", "--nologo", "-v", "q")
  if ($r.Code -ne 0) { throw "dotnet build do InstallerTool falhou (código $($r.Code)): $($r.Out.Trim()) $($r.Err.Trim())" }
}
function Find-Iscc {
  foreach ($c in @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")) {
    if ($c -and (Test-Path -LiteralPath $c -PathType Leaf)) { return $c }
  }
  $cmd = Get-Command "ISCC" -ErrorAction SilentlyContinue
  if ($cmd) { return $cmd.Source }
  return $null
}

function Invoke-Prepare([string]$given) {
  $dir = FullPath $given
  $why = FolderProblem $dir
  if ($why) { PreAbort "pasta recusada: $why"; return }
  if ((Test-Path -LiteralPath $dir) -and @(Get-ChildItem -LiteralPath $dir -Force).Count -gt 0) { PreAbort "$dir já existe e não está vazia (use uma pasta nova)"; return }
  if (-not (Find-Iscc)) { PreAbort "Inno Setup 6 não encontrado: sem ele o publish.ps1 gera um .zip, e a atualização precisa do instalador"; return }
  $r = Run-Git @("-C", $Root, "rev-parse", "--verify", "$Commit^{commit}")
  $sha = $r.Out.Trim()
  if ($r.Code -ne 0 -or $sha -notmatch '^[0-9a-f]{40}$') { PreAbort "commit não encontrado: $Commit"; return }
  $repo = Join-Path $dir "repo"
  $keys = Join-Path $dir "chaves"
  $testKey = Join-Path $keys "instalador-teste.key"
  New-Item -ItemType Directory -Force $dir, $keys | Out-Null
  [IO.File]::WriteAllText((Join-Path $dir $MarkerName), "Ensaio da atualização (L.41), criado em $(Get-Date -Format s) a partir de $sha. Apague só com update-e2e.ps1 -Cleanup.`n", $utf8)
  "Pasta do ensaio: $dir"
  "Commit: $sha"

  # O worktree descartável, sem branch (--detach): nunca é commitado nem enviado.
  $r = Run-Git @("-C", $Root, "worktree", "add", "--detach", $repo, $sha)
  if ($r.Code -ne 0) { throw "git worktree add falhou (código $($r.Code)): $($r.Err.Trim())" }
  "Worktree descartável: $repo (sem branch, --detach)"

  # A chave de TESTE do instalador, pelo InstallerTool do próprio worktree (a privada fica só no arquivo).
  Build-InstallerTool $repo
  $tool = InstallerToolOf $repo
  $r = Run-Tool $tool @("installer-keygen", "--out", $testKey)
  $m = [regex]::Match($r.Out, "Chave pública do instalador: (\S+)")
  if ($r.Code -ne 0 -or -not $m.Success) { throw "InstallerTool installer-keygen falhou (código $($r.Code)): $($r.Err)" }
  $public = $m.Groups[1].Value
  [IO.File]::WriteAllText((Join-Path $keys "publica-teste.txt"), $public, $utf8)

  # A troca da linha: só a pública de produção, dentro do ProductionText.
  $keysFile = Join-Path $repo "src\PitWall.Online\InstallerKeys.cs"
  $bytes = [IO.File]::ReadAllBytes($keysFile)
  $bom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
  $lines = [IO.File]::ReadAllText($keysFile, [Text.Encoding]::UTF8) -split "`r?`n"
  $start = -1
  for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i] -match 'string\[\] ProductionText') { $start = $i; break } }
  if ($start -lt 0) { throw "ProductionText não encontrado em $keysFile" }
  $keyLines = @()
  for ($i = $start + 1; $i -lt $lines.Count -and $lines[$i].Trim() -ne "];"; $i++) {
    if ($lines[$i] -match '^\s*"[A-Za-z0-9+/]{43}=",') { $keyLines += $i }
  }
  if ($keyLines.Count -ne 1) { throw "esperava uma pública de produção no ProductionText e achei $($keyLines.Count)" }
  $lines[$keyLines[0]] = '        "' + $public + '", // CHAVE DE TESTE do ensaio L.41 (worktree descartável: nunca commitar)'
  $eol = if ([IO.File]::ReadAllText($keysFile).Contains("`r`n")) { "`r`n" } else { "`n" }
  [IO.File]::WriteAllText($keysFile, ($lines -join $eol), (New-Object System.Text.UTF8Encoding($bom)))
  $diff = @((Run-Git @("-C", $repo, "diff", "--numstat")).Out -split "`r?`n" | Where-Object { $_ })
  if ($diff.Count -ne 1 -or $diff[0] -notmatch '^1\s+1\s+src/PitWall\.Online/InstallerKeys\.cs$') { throw "a troca mudou mais que uma linha: $($diff -join ' | ')" }
  "Troca: 1 linha em src\PitWall.Online\InstallerKeys.cs (a pública de teste no lugar da de produção), só no worktree descartável"

  # Com a linha trocada, o InstallerTool Release do worktree aceita a chave de teste (o mesmo installer-check do publish).
  Build-InstallerTool $repo
  $r = Run-Tool $tool @("installer-check", "--private", $testKey)
  if ($r.Code -ne 0) { throw "installer-check com a chave de teste falhou (código $($r.Code)): $($r.Err)" }
  "installer-check: a chave de teste confere com a pública do worktree descartável"
  "Chave pública de teste: $public"
  "Chave privada de teste: $testKey (só o caminho; fica na pasta do ensaio e sai no -Cleanup)"
  ""
  # -Thumbprint '' desliga o Authenticode (publish.ps1: sem ele, $signtool fica nulo e o ISCC não assina): um
  # PITWALL_SIGN_THUMBPRINT no terminal não assina o instalador de teste com o certificado de verdade nem vai à rede
  # pelo timestamp. Pelo -Command, e não pelo -File: o PowerShell 5.1 some com o "" passado a um .exe, e o
  # powershell -File recusaria o -Thumbprint sem valor (conferido em 28/11).
  $publishPs = ("$repo\build\publish.ps1").Replace("'", "''")
  $keyPs = $testKey.Replace("'", "''")
  "Agora o Guilherme, num PowerShell dele (o hook nega o publish aos agentes), nesta ordem:"
  "  powershell -NoProfile -ExecutionPolicy Bypass -Command `"& '$publishPs' -Version $OldVersion -Thumbprint '' -InstallerKey '$keyPs'`""
  "  powershell -NoProfile -ExecutionPolicy Bypass -Command `"& '$publishPs' -Version $NewVersion -SkipTests -Thumbprint '' -InstallerKey '$keyPs'`""
  "Depois: powershell -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Pack `"$dir`""
  "RESULTADO: OK · pasta do ensaio em $dir"
}

function Invoke-Pack([string]$given) {
  $dir = EnsaioFolder $given
  # Regra 9: o Sandbox abre na tela do PC, e a checagem do iRacing dentro dele não enxerga o PC; quem confere é o -Pack.
  if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { PreAbort "iRacing aberto no PC: o ensaio abre o Sandbox na tela; feche o jogo e rode o -Pack de novo"; return }
  $repo = Join-Path $dir "repo"
  $keys = Join-Path $dir "chaves"
  $testKey = Join-Path $keys "instalador-teste.key"
  $public = ([IO.File]::ReadAllText((Join-Path $keys "publica-teste.txt"))).Trim()
  $tool = InstallerToolOf $repo
  if (-not (Test-Path -LiteralPath $tool -PathType Leaf)) { throw "falta o InstallerTool do worktree ($tool): rode o -Prepare de novo numa pasta nova" }
  $artifacts = Join-Path $repo "artifacts"
  $found = [ordered]@{}
  foreach ($v in @($OldVersion, $NewVersion)) {
    $exe = Join-Path $artifacts "PitWallHUD-Setup-$v.exe"
    foreach ($f in @($exe, "$exe.sha256", "$exe.sig")) { if (-not (Test-Path -LiteralPath $f -PathType Leaf)) { throw "falta $f (rode o publish.ps1 -Version $v que o -Prepare imprimiu)" } }
    $hash = Sha256Of $exe
    $published = ([IO.File]::ReadAllText("$exe.sha256")).Trim()
    if ($published.Length -lt 64 -or $published.Substring(0, 64) -cne $hash) { throw "o .sha256 da $v não confere com o instalador" }
    $r = Run-Tool $tool @("installer-verify", "--file", $exe, "--version", $v, "--public", $public)
    if ($r.Code -ne 0) { throw "o .sig da $v não confere com a pública de teste (código $($r.Code)): $($r.Out.Trim())" }
    $found[$v] = @{ Exe = $exe; Hash = $hash }
    "$v`: $exe ($([math]::Round((Get-Item -LiteralPath $exe).Length / 1MB, 1)) MB), SHA-256 e .sig da chave de teste conferem"
  }

  $entrada = Join-Path $dir "entrada"
  $saida = Join-Path $dir "saida"
  if (Test-Path -LiteralPath $entrada) { Remove-Item -LiteralPath $entrada -Recurse -Force }
  if ((Test-Path -LiteralPath $saida) -and @(Get-ChildItem -LiteralPath $saida -Force).Count -gt 0) {
    $old = Join-Path $dir ("saida-anterior-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
    Move-Item -LiteralPath $saida -Destination $old
    "A saida de uma rodada anterior ficou em $old"
  }
  $negDir = Join-Path $entrada "negativos"
  New-Item -ItemType Directory -Force $entrada, $saida, $negDir | Out-Null
  foreach ($v in @($OldVersion, $NewVersion)) {
    foreach ($ext in @("", ".sha256", ".sig")) { Copy-Item -LiteralPath ($found[$v].Exe + $ext) -Destination $entrada }
  }

  # Negativos: o instalador real da 0.0.91 com outro número; só o .sha256 e o .sig de cada um vão para entrada\ (no
  # Sandbox, o servidor serve os bytes da 0.0.91 com o nome do negativo).
  $otherKey = Join-Path $keys "outra-chave-teste.key"
  if (-not (Test-Path -LiteralPath $otherKey)) {
    $r = Run-Tool $tool @("installer-keygen", "--out", $otherKey)
    if ($r.Code -ne 0) { throw "InstallerTool installer-keygen (a outra chave) falhou (código $($r.Code)): $($r.Err)" }
  }
  $work = Join-Path $dir "trabalho"
  New-Item -ItemType Directory -Force $work | Out-Null
  try {
    foreach ($n in $NegativeCases) {
      $name = "PitWallHUD-Setup-$($n.Version).exe"
      $copy = Join-Path $work $name
      Copy-Item -LiteralPath $found[$NewVersion].Exe -Destination $copy -Force
      $hash = if ($n.Case -eq "sha-trocado") { $found[$OldVersion].Hash } else { $found[$NewVersion].Hash }
      [IO.File]::WriteAllText((Join-Path $negDir "$name.sha256"), "$hash  $name`n", $utf8)
      if ($n.Sig) {
        $signer = if ($n.Sig -eq "outra") { $otherKey } else { $testKey }
        $r = Run-Tool $tool @("installer-sign", "--private", $signer, "--file", $copy, "--version", $n.Version)
        if ($r.Code -ne 0) { throw "installer-sign da $($n.Version) falhou (código $($r.Code)): $($r.Err)" }
        # Conferência no PC: com a pública de teste, o .sig da 0.0.92 vale (só o .sha256 está errado) e o da 0.0.93 não.
        $r = Run-Tool $tool @("installer-verify", "--file", $copy, "--version", $n.Version, "--public", $public)
        $want = if ($n.Sig -eq "outra") { 3 } else { 0 }
        if ($r.Code -ne $want) { throw "o .sig da $($n.Version) deu código $($r.Code) no installer-verify (esperava $want)" }
        Copy-Item -LiteralPath "$copy.sig" -Destination $negDir
      }
      "negativo $($n.Version) ($($n.Case)): .sha256 $(if ($n.Case -eq 'sha-trocado') { 'da 0.0.90 (trocado)' } else { 'certo' }), $(if ($n.Sig -eq 'outra') { '.sig de outra chave de teste' } elseif ($n.Sig) { '.sig da chave de teste' } else { 'sem .sig' })"
    }
  }
  finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }

  Copy-Item -LiteralPath $PSCommandPath -Destination (Join-Path $entrada "update-e2e.ps1")
  Copy-Item -LiteralPath (Join-Path $repo "src\PitWall.UI\Localization\Strings.resx") -Destination $entrada
  $manifest = [ordered]@{
    created = (Get-Date -Format s); old = $OldVersion; new = $NewVersion; publicKey = $public; network = [bool]$Network
    sha256 = [ordered]@{ old = $found[$OldVersion].Hash; new = $found[$NewVersion].Hash }
  }
  [IO.File]::WriteAllText((Join-Path $entrada "ensaio.json"), (ConvertTo-Json -InputObject $manifest -Depth 4), $utf8)

  $net = if ($Network) { "Default" } else { "Disable" }
  foreach ($wsb in @(@{ File = "ensaio.wsb"; Part = "update" }, @{ File = "ensaio-automatico.wsb"; Part = "auto" })) {
    $cmd = "powershell.exe -NoExit -NoProfile -ExecutionPolicy Bypass -File $InEntrada\update-e2e.ps1 -Inside -Part $($wsb.Part)"
    $xml = @"
<Configuration>
  <Networking>$net</Networking>
  <ClipboardRedirection>Disable</ClipboardRedirection>
  <PrinterRedirection>Disable</PrinterRedirection>
  <AudioInput>Disable</AudioInput>
  <VideoInput>Disable</VideoInput>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>$([Security.SecurityElement]::Escape($entrada))</HostFolder>
      <SandboxFolder>$InEntrada</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
    <MappedFolder>
      <HostFolder>$([Security.SecurityElement]::Escape($saida))</HostFolder>
      <SandboxFolder>$InSaida</SandboxFolder>
      <ReadOnly>false</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <LogonCommand>
    <Command>$([Security.SecurityElement]::Escape($cmd))</Command>
  </LogonCommand>
</Configuration>
"@
    [IO.File]::WriteAllText((Join-Path $dir $wsb.File), $xml, $utf8)
  }
  if ($Network) { "ATENÇÃO: -Network: o Sandbox abre COM rede (plano B). Só com a decisão do Guilherme." }
  ""
  "Pronto. No PC, com o Windows Sandbox ligado:"
  "  passos 1 a 5:          $(Join-Path $dir 'ensaio.wsb')  (dois cliques; o roteiro começa sozinho dentro do Sandbox)"
  "  passo 6 (opcional):    $(Join-Path $dir 'ensaio-automatico.wsb')  (num Sandbox novo, depois de fechar o primeiro)"
  "  resultado:             $saida\resultado-update.txt e resultado-auto.txt"
  "No fim: powershell -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Cleanup `"$dir`""
  "RESULTADO: OK · entrada e .wsb em $dir"
}

function Worktrees { (Run-Git @("-C", $Root, "worktree", "list", "--porcelain")).Out -split "`r?`n" | Where-Object { $_ -like "worktree *" } | ForEach-Object { $_.Substring(9).Trim() } }
function Invoke-Cleanup([string]$given) {
  $dir = EnsaioFolder $given
  if (Get-Process -Name "WindowsSandbox", "WindowsSandboxClient", "WindowsSandboxRemoteSession", "WindowsSandboxServer" -ErrorAction SilentlyContinue) { PreAbort "o Windows Sandbox está aberto: feche-o antes (ele usa as pastas do ensaio)"; return }
  $repo = Join-Path $dir "repo"
  $repoSlash = $repo.Replace('\', '/')
  $listed = @(Worktrees)
  if ($listed | Where-Object { $_ -ieq $repoSlash -or $_ -ieq $repo }) {
    # A linha trocada volta antes (assim o worktree fica limpo e sai sem --force); artifacts\, bin\ e obj\ são ignorados.
    $r = Run-Git @("-C", $repo, "checkout", "--", "src/PitWall.Online/InstallerKeys.cs")
    if ($r.Code -ne 0) { throw "não deu para desfazer a troca no worktree descartável: $($r.Err.Trim())" }
    $dirty = @((Run-Git @("-C", $repo, "status", "--porcelain")).Out -split "`r?`n" | Where-Object { $_ })
    if ($dirty.Count -gt 0) { throw "o worktree descartável tem mudanças além da troca: $($dirty -join ' | '). Nada apagado; confira à mão." }
    $r = Run-Git @("-C", $Root, "worktree", "remove", $repo)
    if ($r.Code -ne 0) {
      # Neste PC, o git apaga a pasta do worktree e às vezes não consegue apagar o registro em .git\worktrees\<nome>
      # ("Permission denied"; L.41, 28/11). Com a pasta já fora, é só o registro: AVISO com o comando, e segue.
      $m = [regex]::Match($r.Err, "failed to delete '([^']*[\\/]\.git[\\/]worktrees[\\/][^'\\/]+)'")
      if (-not $m.Success -or (Test-Path -LiteralPath $repo)) { throw "git worktree remove falhou (código $($r.Code)): $($r.Err.Trim()). Nada mais apagado." }
      "o git apagou o worktree descartável, mas não o registro $($m.Groups[1].Value.Replace('/', '\')) (Permission denied)"
    }
    else { "worktree descartável removido: $repo" }
  }
  elseif (Test-Path -LiteralPath $repo) { throw "a pasta $repo existe, mas não é um worktree registrado: confira à mão. Nada apagado." }
  else { "o worktree $repo não está registrado nem existe (já removido numa rodada anterior)" }
  Run-Git @("-C", $Root, "worktree", "prune") | Out-Null
  # O registro que sobrou (deste worktree ou de um -Cleanup interrompido): o arquivo gitdir dele aponta para $repo.
  $leftovers = @(LeftoverRegistrations $repoSlash)
  $still = @(Worktrees | Where-Object { $_ -ieq $repoSlash -or $_ -ieq $repo })
  if ($still.Count -gt 0 -and $leftovers.Count -eq 0) { throw "o registro do worktree continua: $repo" }
  # De novo, logo antes de apagar: a marca e as travas de pasta.
  $dir = EnsaioFolder $dir
  Remove-Item -LiteralPath $dir -Recurse -Force
  if (Test-Path -LiteralPath $dir) { "AVISO: a pasta ficou (arquivo em uso?): $dir"; "RESULTADO: FALHOU"; return }
  "pasta do ensaio apagada: $dir"
  if ($leftovers.Count -gt 0) {
    foreach ($reg in $leftovers) {
      "AVISO: sobrou o registro do worktree descartável em $reg (o git não conseguiu apagá-lo; ele não aponta para pasta nenhuma). O Guilherme limpa, num PowerShell dele:"
      "  attrib -R -P `"$reg\*`" /S /D; Remove-Item -Recurse -Force `"$reg`""
    }
    "RESULTADO: OK (com aviso: o registro do worktree ficou; o comando está acima)"
    return
  }
  "RESULTADO: OK"
}
# As pastas de .git\worktrees cujo gitdir aponta para o worktree dado (o caminho com /): o registro que o git deixou.
function LeftoverRegistrations([string]$repoSlash) {
  $common = (Run-Git @("-C", $Root, "rev-parse", "--path-format=absolute", "--git-common-dir")).Out.Trim()
  $base = Join-Path $common "worktrees"
  if (-not $common -or -not (Test-Path -LiteralPath $base)) { return }
  foreach ($d in @(Get-ChildItem -LiteralPath $base -Directory -Force -ErrorAction SilentlyContinue)) {
    $gitdir = Join-Path $d.FullName "gitdir"
    $target = if (Test-Path -LiteralPath $gitdir) { ([IO.File]::ReadAllText($gitdir)).Trim().Replace('\', '/') } else { "" }
    # Sem o gitdir (já meio apagado), vale o nome do registro igual ao da pasta (repo, repo1…) e a pasta inexistente.
    if ($target -ieq "$repoSlash/.git" -or (-not $target -and $d.Name -match '^repo\d*$')) { $d.FullName }
  }
}

if ($Prepare) { try { Invoke-Prepare $Prepare } catch { "ERRO: $($_.Exception.Message)"; "RESULTADO: FALHOU" }; return }
if ($Pack) { try { Invoke-Pack $Pack } catch { "ERRO: $($_.Exception.Message)"; "RESULTADO: FALHOU" }; return }
if ($Cleanup) { try { Invoke-Cleanup $Cleanup } catch { "ERRO: $($_.Exception.Message)"; "RESULTADO: FALHOU" }; return }

# =====================================================================================================================
# Dentro do Windows Sandbox (-Inside)
# =====================================================================================================================
# Só no usuário do Sandbox: no PC, o instalador usaria a pasta, o AppId e o mutex do app de verdade.
if ($env:USERNAME -ne $SandboxUser) { PreAbort "-Inside só roda dentro do Windows Sandbox (usuário $SandboxUser; este é $env:USERNAME)"; return }
# Só vale dentro do Sandbox, que não enxerga os processos do PC: o iRacing do PC é conferido no -Pack (regra 9).
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { PreAbort "iRacing aberto: abortado"; return }
$manifestFile = Join-Path $InEntrada "ensaio.json"
if (-not (Test-Path -LiteralPath $manifestFile)) { PreAbort "falta $manifestFile (a pasta do -Pack não foi mapeada?)"; return }
$manifest = [IO.File]::ReadAllText($manifestFile, [Text.Encoding]::UTF8) | ConvertFrom-Json
New-Item -ItemType Directory -Force $InSaida | Out-Null
$shots = Join-Path $InSaida "fotos-$Part"
New-Item -ItemType Directory -Force $shots | Out-Null
$resultFile = Join-Path $InSaida "resultado-$Part.txt"
if (Test-Path -LiteralPath $resultFile) { Remove-Item -LiteralPath $resultFile -Force }
$installDir = Join-Path $env:LOCALAPPDATA "Programs\PitWall HUD"
$installExe = Join-Path $installDir "PitWallHUD.exe"
$uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppId"

[xml]$resx = [IO.File]::ReadAllText((Join-Path $InEntrada "Strings.resx"), [Text.Encoding]::UTF8)
$T = @{}
foreach ($d in $resx.root.data) { $T[[string]$d.name] = [string]$d.value }

Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
$e2e = @'
using System; using System.Collections.Generic; using System.Net; using System.Net.Sockets; using System.Runtime.InteropServices;
using System.Text; using System.Threading;

public static class E2EWin {
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; } }

// Imitação mínima de GET /releases do GitHub, só em 127.0.0.1, numa porta livre: o JSON de SetJson em /releases,
// GET /dl/<nome> só para os arquivos de Serve e 404 no resto; guarda a primeira linha e o User-Agent de cada pedido.
// O corpo sai em pedaços de 64 KB (o instalador tem dezenas de MB).
public sealed class E2EReleases : IDisposable {
 private readonly TcpListener _listener;
 private volatile byte[] _body = new byte[0];
 private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
 private readonly List<string> _requests = new List<string>();
 private volatile bool _stopped;
 public int Port { get; private set; }
 public E2EReleases() {
  _listener = new TcpListener(IPAddress.Loopback, 0);
  _listener.Start();
  Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
  Thread t = new Thread(Loop); t.IsBackground = true; t.Start(); }
 public bool Running { get { return !_stopped; } }
 public void SetJson(string json) { _body = Encoding.UTF8.GetBytes(json); }
 public string[] Requests() { lock (_requests) { return _requests.ToArray(); } }
 public void Serve(string name, byte[] bytes) { lock (_files) { _files[name] = bytes; } }
 private void Loop() {
  while (!_stopped) {
   TcpClient client;
   try { client = _listener.AcceptTcpClient(); } catch { return; }
   try { Answer(client); } catch { } finally { client.Close(); } } }
 private void Answer(TcpClient client) {
  client.ReceiveTimeout = 10000; client.SendTimeout = 30000;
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
  lock (_requests) { _requests.Add(DateTime.Now.ToString("HH:mm:ss") + " " + first + " | " + agent); }
  string[] parts = first.Split(' ');
  bool ok = parts.Length >= 2 && parts[0] == "GET" && (parts[1] == "/releases" || parts[1].StartsWith("/releases?"));
  byte[] file = null;
  if (!ok && parts.Length >= 2 && parts[0] == "GET" && parts[1].StartsWith("/dl/")) {
   lock (_files) { _files.TryGetValue(parts[1].Substring(4), out file); } }
  byte[] body = file ?? (ok ? _body : Encoding.UTF8.GetBytes("{\"message\":\"Not Found\"}"));
  string type = file != null ? "application/octet-stream" : "application/json; charset=utf-8";
  byte[] header = Encoding.ASCII.GetBytes("HTTP/1.1 " + (ok || file != null ? "200 OK" : "404 Not Found")
   + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
  stream.Write(header, 0, header.Length);
  for (int off = 0; off < body.Length; off += 65536) stream.Write(body, off, Math.Min(65536, body.Length - off));
  stream.Flush(); }
 public void Dispose() { _stopped = true; try { _listener.Stop(); } catch { } } }
'@
Add-Type -TypeDefinition $e2e
[E2EWin]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]; $Walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker

# --- Registro: cada passo vai para o arquivo na hora (um Sandbox fechado no meio deixa o que já rodou) ---------------
$script:results = New-Object System.Collections.Generic.List[string]
$script:stepN = 0
function Say([string]$text) {
  Write-Host $text
  [IO.File]::AppendAllText($resultFile, $text + "`r`n", $utf8Bom)
}
# Um passo; no primeiro FALHOU, para (o finally fecha tudo e copia os registros).
function Step([string]$what, [bool]$ok, [string]$detail = "") {
  $script:stepN++
  $line = "{0} · {1:00} · {2}{3}" -f $(if ($ok) { "PASSOU" } else { "FALHOU" }), $script:stepN, $what, $(if ($detail) { " ($detail)" } else { "" })
  $script:results.Add($line); Say $line
  if (-not $ok) { throw "PAROU no passo $($script:stepN): $what" }
}
function WaitFor([scriptblock]$Until, [int]$TimeoutMs = 10000) {
  $sw = [Diagnostics.Stopwatch]::StartNew()
  do {
    try { if (& $Until) { return $true } } catch { }
    Start-Sleep -Milliseconds 500
  } while ($sw.ElapsedMilliseconds -lt $TimeoutMs)
  return $false
}
function ReadShared([string]$path) {
  if (-not $path -or -not (Test-Path -LiteralPath $path)) { return @() }
  $fs = [IO.File]::Open($path, 'Open', 'Read', 'ReadWrite')
  try { $reader = New-Object IO.StreamReader($fs, [Text.Encoding]::UTF8); return @($reader.ReadToEnd() -split "`r?`n" | Where-Object { $_ }) }
  finally { $fs.Dispose() }
}
function LogOf([string]$dataDir) {
  $dir = Join-Path $dataDir "logs"
  if (-not (Test-Path -LiteralPath $dir)) { return @() }
  foreach ($file in Get-ChildItem -LiteralPath $dir -Filter *.log) { ReadShared $file.FullName }
}
function LogHas([string]$dataDir, [string]$pattern) { @(LogOf $dataDir | Where-Object { $_ -match $pattern }).Count -gt 0 }
function VersionOf([string]$file) {
  if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { return "" }
  ([Diagnostics.FileVersionInfo]::GetVersionInfo($file).ProductVersion -split '\+')[0]
}
function DisplayVersion { $k = Get-ItemProperty -LiteralPath $uninstallKey -ErrorAction SilentlyContinue; if ($k) { [string]$k.DisplayVersion } else { "" } }
# O instalador baixado e o .tmp que ele extrai têm o mesmo nome (PitWallHUD-Setup-<versão>).
function SetupRunning { @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like "PitWallHUD-Setup*" }).Count -gt 0 }
function AppProcesses { @(Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue) }

# --- Dados de teste -------------------------------------------------------------------------------------------------
$overlaysOff = (@("standings", "relative", "inputs", "fuel", "session", "delta", "radar", "map", "sectors") | ForEach-Object { """$_"": { ""enabled"": false, ""showIn"": ""Practice, Qualify, Race"", ""scale"": 1.0, ""opacityOverride"": null, ""placement"": null }" }) -join ", "
# Fora do padrão de propósito: perfil "Ensaio" ativo, tema claro, janela grande, desempenho econômico, tabelas a 5 Hz.
function SettingsJson([bool]$auto) {
  '{ "schemaVersion": 2, "onboardingDone": true, "userName": "", "language": "Portuguese", "theme": "Light", "windowSize": "Largest", "overlayOpacity": 0.7, "activeProfile": "Ensaio", "startup": { "startWithWindows": false, "startMinimized": false, "closeToTray": false }, "performance": { "tableRefreshHz": 5, "gpuAcceleration": false, "lowCpu": true }, "updates": { "auto": ' + $(if ($auto) { "true" } else { "false" }) + ', "channel": "Stable" }, "notifications": { "updates": false, "supportReminder": false, "backupCreated": false }, "backup": { "auto": false } }'
}
function ProfileJson([string]$name) { '{ "schemaVersion": ' + $profileSchema + ', "name": "' + $name + '", "overlays": { ' + $overlaysOff + ' } }' }
function Write-Data([string]$dataDir, [bool]$auto) {
  New-Item -ItemType Directory -Force (Join-Path $dataDir "profiles") | Out-Null
  [IO.File]::WriteAllText((Join-Path $dataDir "settings.json"), (SettingsJson $auto), $utf8)
  foreach ($p in @("Padrão", "Ensaio")) { [IO.File]::WriteAllText((Join-Path $dataDir "profiles\$p.json"), (ProfileJson $p), $utf8) }
}
# Os hashes dos dados, fora logs\ e cache\; nos perfis, sem o lastUsedUtc (o app grava a hora a cada abertura).
function DataHashes([string]$dataDir) {
  $out = [ordered]@{}
  $sha = [Security.Cryptography.SHA256]::Create()
  try {
    foreach ($f in @(Get-ChildItem -LiteralPath $dataDir -Recurse -File | Sort-Object FullName)) {
      $rel = $f.FullName.Substring($dataDir.Length).TrimStart('\')
      if ($rel -match '^(logs|cache)\\') { continue }
      $text = [IO.File]::ReadAllText($f.FullName, [Text.Encoding]::UTF8)
      if ($rel -like "profiles\*") { $text = [regex]::Replace($text, '"lastUsedUtc"\s*:\s*("[^"]*"|null)\s*,?', '') }
      $out[$rel] = ([BitConverter]::ToString($sha.ComputeHash($utf8.GetBytes($text))) -replace '-', '').Substring(0, 16).ToLowerInvariant()
    }
  }
  finally { $sha.Dispose() }
  $out
}
function HashesText($h) { (@($h.Keys | ForEach-Object { "$_=$($h[$_])" }) -join ", ") }
function Copy-Data([string]$dataDir, [string]$to) {
  New-Item -ItemType Directory -Force $to | Out-Null
  foreach ($f in @(Get-ChildItem -LiteralPath $dataDir -Recurse -File)) {
    $rel = $f.FullName.Substring($dataDir.Length).TrimStart('\')
    if ($rel -match '^(logs|cache)\\') { continue }
    $target = Join-Path $to $rel
    New-Item -ItemType Directory -Force (Split-Path -Parent $target) | Out-Null
    Copy-Item -LiteralPath $f.FullName -Destination $target
  }
}

# --- Servidor de releases ---------------------------------------------------------------------------------------------
function SetupName([string]$v) { "PitWallHUD-Setup-$v.exe" }
function ReleaseItem([string]$v, [bool]$sig) {
  $setup = SetupName $v
  $base = "http://127.0.0.1:$($script:releases.Port)/dl/"
  $assets = @(
    [ordered]@{ name = $setup; browser_download_url = $base + $setup; size = $script:newBytes.Length },
    [ordered]@{ name = $setup + ".sha256"; browser_download_url = $base + $setup + ".sha256"; size = 64 }
  )
  if ($sig) { $assets += [ordered]@{ name = $setup + ".sig"; browser_download_url = $base + $setup + ".sig"; size = 89 } }
  [ordered]@{ tag_name = "v$v"; name = $v; body = "Ensaio da atualização (L.41)"; draft = $false; prerelease = $false; html_url = $DeadUrl + "releases/v$v"; assets = $assets }
}
function Publish-Releases($items) { $script:releases.SetJson((ConvertTo-Json -InputObject @($items) -Depth 6 -Compress)) }
function ServeFile([string]$name, [string]$path) { $script:releases.Serve($name, [IO.File]::ReadAllBytes($path)) }
function UpdateUrl { "http://127.0.0.1:$($script:releases.Port)/releases" }
function ServerJson {
  $wc = New-Object Net.WebClient
  $wc.Proxy = $null; $wc.Encoding = [Text.Encoding]::UTF8; $wc.Headers.Add("User-Agent", "pitwall-ensaio")
  try { return $wc.DownloadString((UpdateUrl)) } catch { return $null } finally { $wc.Dispose() }
}
function Asked([string]$file, [string]$agentVersion) {
  @($script:releases.Requests() | Where-Object { $_ -match ("GET /dl/" + [regex]::Escape($file) + " ") -and $_ -match ("PitWallHUD/" + [regex]::Escape($agentVersion)) }).Count
}

# --- O app ------------------------------------------------------------------------------------------------------------
# As três variáveis (no passo 6, sem PITWALL_DATA_DIR: é a pasta padrão do usuário do Sandbox, de propósito).
function Start-App([string]$dataDir) {
  # Só dentro do Sandbox (não enxerga o PC; o iRacing do PC é conferido no -Pack).
  if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { throw "iRacing aberto: o app não abre" }
  if ((AppProcesses).Count -gt 0) { throw "o PitWall HUD já está aberto" }
  $psi = New-Object System.Diagnostics.ProcessStartInfo $installExe
  $psi.UseShellExecute = $false; $psi.WorkingDirectory = $installDir
  $psi.EnvironmentVariables.Remove("PITWALL_DATA_DIR")
  if ($dataDir) { $psi.EnvironmentVariables["PITWALL_DATA_DIR"] = $dataDir }
  $psi.EnvironmentVariables["PITWALL_UPDATE_URL"] = (UpdateUrl)
  $psi.EnvironmentVariables["PITWALL_SDK_SUFFIX"] = "-sim"
  $psi.EnvironmentVariables.Remove("PITWALL_UPDATE_KEY")
  $envs = $psi.EnvironmentVariables
  if ($envs["PITWALL_SDK_SUFFIX"] -cne "-sim" -or $envs["PITWALL_UPDATE_URL"] -cne (UpdateUrl) -or [string]$envs["PITWALL_DATA_DIR"] -cne [string]$dataDir) { throw "ambiente do app fora do esperado" }
  if (-not (ServerJson)) { throw "o servidor de releases do roteiro não respondeu" }
  [Diagnostics.Process]::Start($psi)
}
function Cond($prop, $value) { New-Object System.Windows.Automation.PropertyCondition($prop, $value) }
function Shown($el) { try { $r = $el.Current.BoundingRectangle; return ((-not $r.IsEmpty) -and $r.Width -gt 0 -and $r.Height -gt 0) } catch { return $false } }
function Named($scope, [string]$name) { @($scope.FindAll($TS::Descendants, (Cond $AE::NameProperty $name)) | Where-Object { Shown $_ }) }
function HasText($scope, [string]$text) { @(Named $scope $text).Count -gt 0 }
function HasMatch($scope, [string]$pattern) {
  @($scope.FindAll($TS::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { (Shown $_) -and $_.Current.Name -match $pattern }).Count -gt 0
}
function Ancestor($el, $type, [int]$levels) {
  $p = $el
  for ($i = 0; $i -le $levels -and $p; $i++) { if ($p.Current.ControlType.Id -eq $type.Id) { return $p }; $p = $Walker.GetParent($p) }
  return $null
}
function Button($win, [string]$key) {
  foreach ($el in @(Named $win $T[$key])) { $b = Ancestor $el $CT::Button 2; if ($b) { return $b } }
  return $null
}
function MainWindow([int]$procId, [int]$timeoutMs = 60000) {
  $script:win = $null
  WaitFor { $script:win = $AE::RootElement.FindAll($TS::Children, (Cond $AE::ProcessIdProperty $procId)) | Where-Object { $_.Current.Name -eq $T["App.Name"] } | Select-Object -First 1; $null -ne $script:win } $timeoutMs | Out-Null
  $script:win
}
function GoAbout($win) {
  foreach ($el in @(Named $win $T["Nav.About"])) {
    $r = Ancestor $el $CT::RadioButton 6
    if ($r) { $r.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); return (WaitFor { HasText $win $T["About.Updates"] } 10000) }
  }
  return $false
}
# Lista negra: nada que abra navegador, pasta ou fale com um servidor de verdade.
$forbidden = @($T["About.Update.Notes"], $T["About.Update.DownloadPage"], $T["About.AutoUpdate"], $T["Settings.OpenFolder"])
function Guard($el) {
  if (-not $el) { throw "botão não encontrado" }
  $n = [string]$el.Current.Name
  if ($forbidden -contains $n -or $n -match 'Enviar|Ativar|Perdeu|claim') { throw "ABORTADO: o roteiro não clica em '$n'" }
}
# O clique de verdade, para todo botão: espera o botão habilitado (até 60 s, com folga: na porta morta a procura falha
# logo, e o servidor do roteiro responde em segundos; o cliente da API, de 30 s, saiu no GR-020.2) e diz quanto esperou;
# botão que não habilita ou Invoke que lança vira FALHOU com o motivo, não uma exceção crua.
# Rodada no Sandbox de 28/11 (no 4cd62f3): o "Verificar atualizações" fica apagado enquanto o comando dele ainda roda
# (naquela versão, até o mural, que saiu no GR-020, responder na porta morta ou estourar o prazo); o Invoke num botão
# apagado deu "Unrecognized error." e parou o ensaio. A espera fica: o botão continua apagado enquanto a procura roda.
function InvokeButton($el, $win = $null) {
  Guard $el
  $n = [string]$el.Current.Name
  $sw = [Diagnostics.Stopwatch]::StartNew()
  $enabled = WaitFor { $el.Current.IsEnabled } 60000
  $waited = $sw.Elapsed.TotalSeconds
  if (-not $enabled) { Step "botão '$n' habilitado para o clique" $false ("continuou apagado por {0:0.0} s; o Sobre mostrava: {1}" -f $waited, (AboutState $win)) }
  if ($waited -ge 1) { Say ("  · esperou {0:0.0} s o botão '{1}' habilitar" -f $waited, $n) }
  try { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
  catch { Step "clicar em '$n'" $false "o UI Automation recusou o clique: $($_.Exception.InnerException.Message) $($_.Exception.Message); o Sobre mostrava: $(AboutState $win)" }
}
function Press($el) { InvokeButton $el }
# "Baixar e instalar" e "Instalar agora": só com o servidor do roteiro no ar e todo link da release nele.
function PressUpdate($win, [string]$key) {
  $json = ServerJson
  if (-not $json) { throw "ABORTADO antes de '$($T[$key])': o servidor do roteiro não respondeu" }
  $links = @([regex]::Matches($json, '"browser_download_url":"([^"]+)"') | ForEach-Object { $_.Groups[1].Value })
  $mine = "http://127.0.0.1:$($script:releases.Port)/dl/"
  if ($links.Count -eq 0 -or @($links | Where-Object { -not $_.StartsWith($mine, [StringComparison]::Ordinal) }).Count -gt 0) { throw "ABORTADO antes de '$($T[$key])': link fora do servidor do roteiro" }
  $el = Button $win $key
  if (-not $el) { Step "botão '$($T[$key])' na tela" $false "não encontrado" }
  InvokeButton $el $win
}
function CloseApp($proc, $win) {
  try { $win.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() } catch { }
  $proc.WaitForExit(20000)
}
function Shot($win, [string]$slug) {
  try {
    $r = New-Object E2EWin+RECT
    [E2EWin]::GetWindowRect([IntPtr]$win.Current.NativeWindowHandle, [ref]$r) | Out-Null
    $file = Join-Path $shots ("{0:00}-{1}.png" -f $script:stepN, $slug)
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T); $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $bmp.Save($file); $g.Dispose(); $bmp.Dispose()
  }
  catch { Say "foto não tirada ($slug): $($_.Exception.Message)" }
}
# O estado de atualização que o Sobre mostra (os textos About.Update.* do .resx, com {0} casando com qualquer versão),
# para dizer em que estado a tela estava quando um passo estoura o prazo.
$AboutStates = @("Checking", "Downloading", "UpToDate", "Available", "Ready", "CheckFailed", "DownloadFailed", "Rejected")
function StatePattern([string]$template) {
  '^' + (@([regex]::Split($template, '(\{\d+\})') | ForEach-Object { if ($_ -match '^\{\d+\}$') { '.*' } else { [regex]::Escape($_) } }) -join '') + '$'
}
function AboutState($win) {
  if (-not $win) { return "(sem janela)" }
  try {
    $names = @($win.FindAll($TS::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { Shown $_ } | ForEach-Object { [string]$_.Current.Name })
    foreach ($s in $AboutStates) {
      $hit = @($names | Where-Object { $_ -match (StatePattern $T["About.Update.$s"]) }) | Select-Object -First 1
      if ($hit) { return "$s ('$hit')" }
    }
    return "nenhum texto de atualização"
  }
  catch { return "não deu para ler ($($_.Exception.Message))" }
}
# Antes de cada "Verificar": o Sobre assentado, sem "procurando…" nem "baixando…" (até 60 s; o tempo vai para o
# resultado). Na 1ª rodada no Sandbox o Guilherme viu "baixando" na tela perto da falha (não confirmado).
function Check($win) {
  $sw = [Diagnostics.Stopwatch]::StartNew()
  $settled = WaitFor { (AboutState $win) -notmatch '^(Checking|Downloading) ' } 60000
  if (-not $settled) { Step "o Sobre assentou antes do '$($T['About.Check'])'" $false ("continuou em {0} por {1:0.0} s" -f (AboutState $win), $sw.Elapsed.TotalSeconds) }
  if ($sw.Elapsed.TotalSeconds -ge 1) { Say ("  · esperou {0:0.0} s o Sobre sair de 'procurando'/'baixando'" -f $sw.Elapsed.TotalSeconds) }
  $el = Button $win "About.Check"
  if (-not $el) { Step "botão '$($T['About.Check'])' na tela" $false "não encontrado; o Sobre mostrava: $(AboutState $win)" }
  InvokeButton $el $win
}
function InstallOld {
  $setup = Join-Path $InEntrada (SetupName $manifest.old)
  Step "instalador da $($manifest.old) igual ao do PC (SHA-256)" ((Sha256Of $setup) -ceq $manifest.sha256.old)
  $log = Join-Path $InSaida "setup-$($manifest.old)-$Part.log"
  $p = Start-Process -FilePath $setup -ArgumentList @("/SILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/LOG=`"$log`"") -PassThru
  # No PowerShell 5.1, sem o handle aberto enquanto o processo vive, o ExitCode pode vir nulo depois da saída.
  $null = $p.Handle
  $done = $p.WaitForExit(300000)
  Step "instalar a $($manifest.old) (/SILENT)" ($done -and $p.ExitCode -eq 0) "código $(if ($done) { $p.ExitCode } else { 'sem resposta em 5 min' })"
  Step "PitWallHUD.exe na pasta do usuário, ProductVersion $($manifest.old)" ((VersionOf $installExe) -ceq $manifest.old) "$installExe`: '$(VersionOf $installExe)'"
  Step "DisplayVersion $($manifest.old) na desinstalação (HKCU, $AppId)" ((DisplayVersion) -ceq $manifest.old) "'$(DisplayVersion)'"
  Start-Sleep -Seconds 5
  Step "o instalador /SILENT não abriu o app" ((AppProcesses).Count -eq 0)
}
function InstalledFiles { @(Get-ChildItem -LiteralPath $installDir -Recurse -File | ForEach-Object { $_.FullName.Substring($installDir.Length).TrimStart('\') } | Where-Object { $_ -notlike "unins*" } | Sort-Object) }

# --- Os passos ----------------------------------------------------------------------------------------------------------
function Run-Update {
  # 1
  InstallOld
  $filesOld = InstalledFiles
  # 2
  Write-Data $InDados $false
  $app = Start-App $InDados
  $win = MainWindow $app.Id
  Step "app $($manifest.old) aberto com PITWALL_DATA_DIR=$InDados" ($null -ne $win) $(if (-not $win) { "a janela não apareceu em 60 s; o app $(if ($app.HasExited) { "fechou (código $($app.ExitCode))" } else { 'continua aberto' })" })
  Step "log: PitWall HUD $($manifest.old) iniciando (em $InDados\logs)" (WaitFor { LogHas $InDados ('PitWall HUD "?' + [regex]::Escape($manifest.old) + '"? iniciando') } 10000)
  Shot $win "aberto-$($manifest.old)"
  Step "fechar pelo X (o app sai: closeToTray desligado)" (CloseApp $app $win)
  Step "nenhum arquivo .bad (perfil ou configuração recusados)" (@(Get-ChildItem -LiteralPath $InDados -Recurse -Filter *.bad).Count -eq 0)
  $before = DataHashes $InDados
  Copy-Data $InDados (Join-Path $InSaida "dados-antes")
  Step "hashes dos dados guardados ($($before.Count) arquivos)" ($before.Count -ge 3) (HashesText $before)
  # 3
  Publish-Releases @((ReleaseItem $manifest.new $true), (ReleaseItem $manifest.old $true))
  $setupNew = Join-Path $InEntrada (SetupName $manifest.new)
  Step "instalador da $($manifest.new) igual ao do PC (SHA-256)" ((Sha256Of $setupNew) -ceq $manifest.sha256.new)
  foreach ($ext in @("", ".sha256", ".sig")) { ServeFile ((SetupName $manifest.new) + $ext) ($setupNew + $ext) }
  $app = Start-App $InDados
  $win = MainWindow $app.Id
  Step "app $($manifest.old) aberto de novo, com o servidor do roteiro em $(UpdateUrl)" ($null -ne $win)
  Step "ir para Sobre" (GoAbout $win)
  Check $win
  $available = $T["About.Update.Available"] -f $manifest.new
  Step "'$available'" (WaitFor { HasText $win $available } 20000)
  Step "log: Atualizações: Available ($($manifest.new))" (WaitFor { LogHas $InDados ('Atualiza\S*: "?Available"? \(' + [regex]::Escape($manifest.new) + '\)') } 5000)
  PressUpdate $win "About.Update.Download"
  $ready = $T["About.Update.Ready"] -f $manifest.new
  Step "'$ready'" (WaitFor { HasText $win $ready } 180000)
  Step "log: Versão $($manifest.new) baixada e conferida" (WaitFor { LogHas $InDados ('Vers\S+ "?' + [regex]::Escape($manifest.new) + '"? baixada e conferida') } 5000)
  $setupName = SetupName $manifest.new
  Step "o servidor recebeu os GETs do .sha256, do .sig e do .exe (User-Agent PitWallHUD/$($manifest.old))" ((Asked "$setupName.sha256" $manifest.old) -ge 1 -and (Asked "$setupName.sig" $manifest.old) -ge 1 -and (Asked $setupName $manifest.old) -ge 1)
  Shot $win "pronta-$($manifest.new)"
  # 4
  $oldPid = $app.Id
  PressUpdate $win "About.Update.Install"
  Step "'$($T['About.Update.Install'])': o app $($manifest.old) fecha" ($app.WaitForExit(60000))
  $script:newApp = $null
  $relaunched = WaitFor { $script:newApp = AppProcesses | Where-Object { $_.Id -ne $oldPid -and $_.Path -ieq $installExe } | Select-Object -First 1; $null -ne $script:newApp } 300000
  Step "o instalador abriu o app de novo (/RELAUNCH=1)" $relaunched
  $app = $script:newApp
  $win = MainWindow $app.Id
  Step "janela do app reaberto" ($null -ne $win)
  Step "o instalador terminou" (WaitFor { -not (SetupRunning) } 180000)
  Step "ProductVersion $($manifest.new)" ((VersionOf $installExe) -ceq $manifest.new) "'$(VersionOf $installExe)'"
  Step "DisplayVersion $($manifest.new)" ((DisplayVersion) -ceq $manifest.new) "'$(DisplayVersion)'"
  Step "log: PitWall HUD $($manifest.new) iniciando em $InDados\logs (o app reaberto herdou as variáveis)" (WaitFor { LogHas $InDados ('PitWall HUD "?' + [regex]::Escape($manifest.new) + '"? iniciando') } 15000)
  $defaultData = Join-Path ([Environment]::GetFolderPath("MyDocuments")) "PitWallHUD"
  $defaultCache = Join-Path $env:LOCALAPPDATA "PitWallHUD"
  Step "nada na pasta padrão ($defaultData, $defaultCache)" (-not (Test-Path -LiteralPath $defaultData) -and -not (Test-Path -LiteralPath $defaultCache))
  Step "ir para Sobre (app reaberto)" (GoAbout $win)
  Step "o Sobre mostra $($manifest.new)" (HasMatch $win ('(^|[^\d.])' + [regex]::Escape($manifest.new) + '($|[^\d])'))
  Shot $win "sobre-$($manifest.new)"
  Step "fechar o app $($manifest.new) pelo X" (CloseApp $app $win)
  $after = DataHashes $InDados
  Copy-Data $InDados (Join-Path $InSaida "dados-depois")
  $diff = @(@($before.Keys) + @($after.Keys) | Sort-Object -Unique | Where-Object { $before[$_] -cne $after[$_] })
  Step "os dados são os mesmos de antes da atualização (hashes, fora logs\ e cache\)" ($diff.Count -eq 0) $(if ($diff.Count) { "diferem: $($diff -join ', '); compare saida\dados-antes e dados-depois" })
  $stale = @(Get-ChildItem -LiteralPath $installDir -Recurse -File | Where-Object { $_.Name -like "PitWall*" -and $_.Extension -in @(".dll", ".exe") -and (VersionOf $_.FullName) -cne $manifest.new } | ForEach-Object { $_.Name })
  Step "todos os PitWall*.dll e .exe na $($manifest.new)" ($stale.Count -eq 0) $(if ($stale.Count) { "na versão velha: $($stale -join ', ')" })
  $filesNew = InstalledFiles
  $extra = @($filesNew | Where-Object { $filesOld -notcontains $_ }); $gone = @($filesOld | Where-Object { $filesNew -notcontains $_ })
  Step "a mesma lista de arquivos da $($manifest.old) ($($filesNew.Count)): nada sobrou nem faltou" ($extra.Count -eq 0 -and $gone.Count -eq 0) $(if ($extra.Count -or $gone.Count) { "a mais: $($extra -join ', '); a menos: $($gone -join ', ')" })
  $cache = Join-Path $InDados "cache\updates"
  $left = @(if (Test-Path -LiteralPath $cache) { Get-ChildItem -LiteralPath $cache -File | ForEach-Object { $_.Name } })
  Step "nada em cache\updates (o instalador baixado saiu)" ($left.Count -eq 0) $(if ($left.Count) { $left -join ', ' })
  $bad = @(LogOf $InDados | Where-Object { $_ -match '\[(ERR|FTL)\]' })
  Step "nenhum [ERR] nem [FTL] no log" ($bad.Count -eq 0) $(if ($bad.Count) { ($bad | Select-Object -First 3) -join ' | ' })
  # 5
  foreach ($n in $NegativeCases) {
    $name = SetupName $n.Version
    $script:releases.Serve($name, $script:newBytes)
    ServeFile "$name.sha256" (Join-Path $InEntrada "negativos\$name.sha256")
    if ($n.Sig) { ServeFile "$name.sig" (Join-Path $InEntrada "negativos\$name.sig") }
  }
  $app = Start-App $InDados
  $win = MainWindow $app.Id
  Step "app $($manifest.new) aberto de novo para os negativos" ($null -ne $win)
  Step "ir para Sobre" (GoAbout $win)
  foreach ($n in $NegativeCases) {
    $name = SetupName $n.Version
    Publish-Releases @((ReleaseItem $n.Version ([bool]$n.Sig)), (ReleaseItem $manifest.new $true))
    Check $win
    $available = $T["About.Update.Available"] -f $n.Version
    Step "$($n.Case): '$available'" (WaitFor { HasText $win $available } 20000)
    PressUpdate $win "About.Update.Download"
    if ($n.Expect -eq "ChecksumMismatch") {
      Step "$($n.Case): '$($T['About.Update.DownloadFailed'])'" (WaitFor { HasText $win $T["About.Update.DownloadFailed"] } 120000)
      Step "$($n.Case): log Download da versão $($n.Version): ChecksumMismatch" (WaitFor { LogHas $InDados ('Download da vers\S+ "?' + [regex]::Escape($n.Version) + '"?: "?ChecksumMismatch"?') } 5000)
    }
    else {
      $rejected = $T["About.Update.Rejected"] -f $n.Version
      Step "$($n.Case): '$rejected'" (WaitFor { HasText $win $rejected } 120000)
      Step "$($n.Case): log recusado: $($n.Expect)" (WaitFor { LogHas $InDados ('Instalador da vers\S+ "?' + [regex]::Escape($n.Version) + '"? recusado: "?' + $n.Expect + '"?') } 5000)
    }
    if ($n.Expect -eq "Unsigned") { Step "$($n.Case): o .exe não foi pedido" ((Asked $name $manifest.new) -eq 0) }
    $left = @(if (Test-Path -LiteralPath $cache) { Get-ChildItem -LiteralPath $cache -File | ForEach-Object { $_.Name } })
    Step "$($n.Case): nada em cache\updates" ($left.Count -eq 0) $(if ($left.Count) { $left -join ', ' })
    Step "$($n.Case): nenhum instalador aberto e o app continua o mesmo" (-not (SetupRunning) -and -not $app.HasExited)
    Shot $win "negativo-$($n.Case)"
  }
  Step "fechar o app $($manifest.new) pelo X" (CloseApp $app $win)
  Step "continua a $($manifest.new) (ProductVersion e DisplayVersion)" ((VersionOf $installExe) -ceq $manifest.new -and (DisplayVersion) -ceq $manifest.new) "'$(VersionOf $installExe)' e '$(DisplayVersion)'"
  $bad = @(LogOf $InDados | Where-Object { $_ -match '\[(ERR|FTL)\]' })
  Step "nenhum [ERR] nem [FTL] no log, no fim" ($bad.Count -eq 0) $(if ($bad.Count) { ($bad | Select-Object -First 3) -join ' | ' })
}

# Passo 6 (opcional): a atualização automática na pasta padrão do usuário do Sandbox.
function Run-Auto {
  $autoData = Join-Path ([Environment]::GetFolderPath("MyDocuments")) "PitWallHUD"
  if (-not $autoData.StartsWith($env:USERPROFILE, [StringComparison]::OrdinalIgnoreCase)) { throw "a pasta padrão não é do usuário do Sandbox: $autoData" }
  InstallOld
  Write-Data $autoData $true
  Publish-Releases @((ReleaseItem $manifest.new $true), (ReleaseItem $manifest.old $true))
  $setupNew = Join-Path $InEntrada (SetupName $manifest.new)
  foreach ($ext in @("", ".sha256", ".sig")) { ServeFile ((SetupName $manifest.new) + $ext) ($setupNew + $ext) }
  $app = Start-App ""
  $win = MainWindow $app.Id
  Step "app $($manifest.old) aberto na pasta padrão ($autoData), sem PITWALL_DATA_DIR" ($null -ne $win)
  Step "a atualização automática vale (sem 'Atualização automática desligada' no log)" (-not (LogHas $autoData 'Atualiza\S+ autom\S+ desligada'))
  Step "sozinho: Atualizações: Available ($($manifest.new)) (a 1ª procura é 1 min depois de abrir)" (WaitFor { LogHas $autoData ('Atualiza\S*: "?Available"? \(' + [regex]::Escape($manifest.new) + '\)') } 180000)
  Step "sozinho: Versão $($manifest.new) baixada e conferida" (WaitFor { LogHas $autoData ('Vers\S+ "?' + [regex]::Escape($manifest.new) + '"? baixada e conferida') } 180000)
  Shot $win "automatico-pronta"
  Step "fechar pelo X" (CloseApp $app $win)
  Step "instalou sozinho ao fechar: DisplayVersion $($manifest.new)" (WaitFor { (DisplayVersion) -ceq $manifest.new } 300000) "'$(DisplayVersion)'"
  Step "o instalador terminou" (WaitFor { -not (SetupRunning) } 180000)
  Start-Sleep -Seconds 10
  Step "sem abrir o app de novo (sem /RELAUNCH)" ((AppProcesses).Count -eq 0)
  Step "ProductVersion $($manifest.new)" ((VersionOf $installExe) -ceq $manifest.new) "'$(VersionOf $installExe)'"
  $app = Start-App ""
  $win = MainWindow $app.Id
  Step "app $($manifest.new) abre" ($null -ne $win)
  Step "log: PitWall HUD $($manifest.new) iniciando" (WaitFor { LogHas $autoData ('PitWall HUD "?' + [regex]::Escape($manifest.new) + '"? iniciando') } 15000)
  $cache = Join-Path $env:LOCALAPPDATA "PitWallHUD\updates"
  Step "nada em %LOCALAPPDATA%\PitWallHUD\updates" (WaitFor { -not (Test-Path -LiteralPath $cache) -or @(Get-ChildItem -LiteralPath $cache -File).Count -eq 0 } 15000)
  Step "fechar pelo X" (CloseApp $app $win)
  $bad = @(LogOf $autoData | Where-Object { $_ -match '\[(ERR|FTL)\]' })
  Step "nenhum [ERR] nem [FTL] no log" ($bad.Count -eq 0) $(if ($bad.Count) { ($bad | Select-Object -First 3) -join ' | ' })
  Copy-Item -LiteralPath (Join-Path $autoData "logs") -Destination (Join-Path $InSaida "logs-auto") -Recurse -Force -ErrorAction SilentlyContinue
}

# --- Execução -----------------------------------------------------------------------------------------------------------
Say "Ensaio da atualização (L.41) · parte $Part · $(Get-Date -Format s) · Windows $([Environment]::OSVersion.Version) · rede do Sandbox: $(if ($manifest.network) { 'LIGADA (plano B)' } else { 'desligada' })"
Say "Instaladores: $($manifest.old) e $($manifest.new), assinados com a chave de teste $($manifest.publicKey)"
# O Sandbox acabou de entrar: a área de trabalho e o UI Automation precisam de uns segundos.
Start-Sleep -Seconds 10
$script:releases = $null
$script:newBytes = $null
try {
  $script:releases = New-Object E2EReleases
  Publish-Releases @()
  Step "servidor de releases em $(UpdateUrl) responde com a rede $(if ($manifest.network) { 'ligada' } else { 'desligada' })" ($null -ne (ServerJson)) $(if (-not $manifest.network) { "se falhar: o loopback não funciona com <Networking>Disable</Networking>; o plano B (-Network no -Pack) é decisão do Guilherme" })
  $script:newBytes = [IO.File]::ReadAllBytes((Join-Path $InEntrada (SetupName $manifest.new)))
  if ($Part -eq "auto") { Run-Auto } else { Run-Update }
}
catch { if ($_.Exception.Message -notlike "PAROU*") { $script:results.Add("FALHOU · roteiro interrompido: $($_.Exception.Message)") }; Say "--- $($_.Exception.Message)" }
finally {
  foreach ($p in @(AppProcesses)) { try { $p.Kill(); $p.WaitForExit(5000) | Out-Null } catch { } }
  if ($script:releases) {
    $lines = [string[]]@($script:releases.Requests())
    $script:releases.Dispose()
    [IO.File]::WriteAllLines((Join-Path $InSaida "servidor-$Part.log"), $lines, $utf8)
  }
  if ($Part -eq "update" -and (Test-Path -LiteralPath (Join-Path $InDados "logs"))) { Copy-Item -LiteralPath (Join-Path $InDados "logs") -Destination (Join-Path $InSaida "logs-update") -Recurse -Force -ErrorAction SilentlyContinue }
}
$fails = @($script:results | Where-Object { $_ -like "FALHOU*" })
$verdict = if ($script:results.Count -eq 0) { "FALHOU (nenhum passo rodou)" } elseif ($fails.Count -eq 0) { "OK" } else { "FALHOU (parou em: $($fails[0]))" }
Say ""
Say "RESULTADO: $verdict · $($script:results.Count) passos · registros em $InSaida (no PC, a pasta saida\ do ensaio)"
Say "Pode fechar o Sandbox (tudo dentro dele é apagado)."
