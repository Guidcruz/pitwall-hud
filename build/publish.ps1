<#
.SYNOPSIS
  Gera o que vai para uma release: o app autocontido (win-x64, leva o .NET junto), assinado se houver certificado, e o
  instalador com o SHA-256 e a assinatura Ed25519 ao lado (o app só instala atualização que confere com os dois).

.DESCRIPTION
  Saída em artifacts\:
    publish\                              o app pronto (o que o instalador copia)
    PitWallHUD-Setup-<versão>.exe         instalador (precisa do Inno Setup 6)
    PitWallHUD-Setup-<versão>.exe.sha256  anexar na release junto com o instalador
    PitWallHUD-Setup-<versão>.exe.sig     anexar também: sem ele, o app recusa a atualização
  Sem o Inno Setup, gera PitWallHUD-<versão>-win-x64.zip no lugar do instalador.

  A assinatura Ed25519 (decisão de 2026-11-24) usa a chave privada só do instalador, que fica no PC do Guilherme, fora
  do repositório e do OneDrive (padrão: %LOCALAPPDATA%\PitWallHUD-release\installer-private.key, gerada uma vez com
  "InstallerTool installer-keygen"). Este script recebe só o CAMINHO dela e o passa ao InstallerTool: nunca lê, imprime ou
  copia a chave. Sem a chave, ou com uma que não é o par da pública embutida no app (InstallerKeys), ele não roda.

  A tag da release no GitHub é "v<versão>"; pré-versões (0.3.0-beta.1) marcadas como "pre-release" só chegam a quem
  escolheu o canal Beta.

.EXAMPLE
  ./build/publish.ps1
  ./build/publish.ps1 -Version 0.3.0-beta.1
  ./build/publish.ps1 -InstallerKey D:\chaves\installer-private.key
  $env:PITWALL_SIGN_THUMBPRINT = "<sha1 do certificado>"; ./build/publish.ps1
#>
param(
  # Padrão: a <Version> do Directory.Build.props.
  [string]$Version,
  [switch]$SkipTests,
  # Caminho da chave privada Ed25519 do instalador (só o caminho; o conteúdo vai direto ao InstallerTool).
  [string]$InstallerKey = (Join-Path $env:LOCALAPPDATA "PitWallHUD-release\installer-private.key"),
  # Certificado de assinatura de código no repositório do Windows (Pessoal), pelo SHA-1.
  [string]$Thumbprint = $env:PITWALL_SIGN_THUMBPRINT,
  [string]$TimestampUrl = "http://timestamp.digicert.com"
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $root "artifacts"
$publish = Join-Path $artifacts "publish"

function Find-Tool([string]$name, [string[]]$candidates) {
  $cmd = Get-Command $name -ErrorAction SilentlyContinue
  if ($cmd) { return $cmd.Source }
  foreach ($c in $candidates) {
    $found = Get-ChildItem $c -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
    if ($found) { return $found.FullName }
  }
  return $null
}

if (-not $Version) {
  $Version = ([xml](Get-Content (Join-Path $root "Directory.Build.props"))).Project.PropertyGroup.Version |
    Where-Object { $_ } | Select-Object -First 1
}
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$') { throw "Versão inválida: $Version (ex.: 0.2.0 ou 0.3.0-beta.1)" }
$numeric = ($Version -split '-')[0]
Write-Host "PitWall HUD $Version"

$dotnet = Find-Tool "dotnet" @("$env:ProgramFiles\dotnet\dotnet.exe")

# A chave do instalador, antes do build demorado: existe, fica fora do repositório e do OneDrive, e é o par da pública
# embutida no app (o InstallerTool em Release só conhece a de produção). Só o caminho é usado aqui.
if (-not (Test-Path -LiteralPath $InstallerKey -PathType Leaf)) {
  throw "Falta a chave do instalador em $InstallerKey (gere uma vez com 'InstallerTool installer-keygen --out <arquivo>' e passe -InstallerKey)"
}
$keyFull = [IO.Path]::GetFullPath($InstallerKey)
$oneDrives = @($env:OneDrive, $env:OneDriveConsumer, $env:OneDriveCommercial) | Where-Object { $_ } | ForEach-Object { [IO.Path]::GetFullPath($_).TrimEnd('\') + '\' }
if ($keyFull.StartsWith($root.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) -or $keyFull -match '\\OneDrive' -or
  @($oneDrives | Where-Object { $keyFull.StartsWith($_, [StringComparison]::OrdinalIgnoreCase) }).Count -gt 0) {
  throw "A chave do instalador não pode ficar no repositório nem no OneDrive: $keyFull"
}
& $dotnet build (Join-Path $root "tools\InstallerTool\InstallerTool.csproj") -c Release --nologo -v q
if ($LASTEXITCODE) { throw "dotnet build do InstallerTool falhou" }
$installerTool = Join-Path $root "tools\InstallerTool\bin\Release\net10.0\InstallerTool.exe"
& $installerTool installer-check --private $keyFull
if ($LASTEXITCODE) { throw "A chave do instalador não confere com a pública do app (InstallerTool installer-check, código $LASTEXITCODE)" }

if (-not $SkipTests) {
  & $dotnet test (Join-Path $root "PitWallHUD.sln") -c Release --nologo -v q
  if ($LASTEXITCODE) { throw "Os testes falharam" }
}

if (Test-Path $publish) { Remove-Item -Recurse -Force $publish }
& $dotnet publish (Join-Path $root "src\PitWall.App\PitWall.App.csproj") -c Release -r win-x64 --self-contained true `
  "-p:Version=$Version" -o $publish --nologo -v q
if ($LASTEXITCODE) { throw "dotnet publish falhou" }

# O .NET vai junto: os avisos de terceiros do runtime acompanham o nosso THIRD-PARTY-NOTICES.txt.
$deps = Get-Content (Join-Path $publish "PitWallHUD.deps.json") -Raw | ConvertFrom-Json
$runtime = ($deps.libraries.PSObject.Properties.Name | Where-Object { $_ -like "runtimepack.Microsoft.NETCore.App.Runtime.win-x64/*" }) -replace '.*/', ''
$pack = Join-Path $env:USERPROFILE ".nuget\packages\microsoft.netcore.app.runtime.win-x64\$runtime"
Copy-Item (Join-Path $pack "THIRD-PARTY-NOTICES.TXT") (Join-Path $publish "dotnet-runtime-THIRD-PARTY-NOTICES.txt")
Copy-Item (Join-Path $pack "LICENSE.TXT") (Join-Path $publish "dotnet-runtime-LICENSE.txt")

$signtool = $null
if ($Thumbprint) {
  $signtool = Find-Tool "signtool" @("${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe")
  if (-not $signtool) { throw "signtool.exe não encontrado (vem com o Windows SDK)" }
  $ours = Get-ChildItem $publish -File | Where-Object { $_.Name -eq "PitWallHUD.exe" -or $_.Name -like "PitWall*.dll" -or $_.Name -eq "PitWallHUD.dll" }
  & $signtool sign /sha1 $Thumbprint /fd sha256 /tr $TimestampUrl /td sha256 /q $ours.FullName
  if ($LASTEXITCODE) { throw "Assinatura falhou" }
  Write-Host "Assinados: $($ours.Count) arquivos"
}

$iscc = Find-Tool "ISCC" @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
  "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
if ($iscc) {
  $isccArgs = @("/Q", "/DAppVersion=$Version", "/DFileVersion=$numeric", "/DPublishDir=$publish", "/DOutputDir=$artifacts")
  if ($signtool) {
    $isccArgs += "/Ssigntool=`"$signtool`" sign /sha1 $Thumbprint /fd sha256 /tr $TimestampUrl /td sha256 /q `$f"
    $isccArgs += "/DSignTool=signtool"
  }
  & $iscc @isccArgs (Join-Path $root "installer\PitWallHUD.iss")
  if ($LASTEXITCODE) { throw "ISCC falhou" }
  $package = Join-Path $artifacts "PitWallHUD-Setup-$Version.exe"
}
else {
  Write-Warning "Inno Setup 6 não encontrado: gerando um .zip no lugar do instalador (a atualização automática precisa do instalador)."
  $package = Join-Path $artifacts "PitWallHUD-$Version-win-x64.zip"
  if (Test-Path $package) { Remove-Item $package }
  # A licença do PitWall HUD (GPL-3.0-or-later) vai junto; no instalador, quem a põe é o PitWallHUD.iss.
  Copy-Item (Join-Path $root "LICENSE") (Join-Path $publish "LICENSE.txt")
  Compress-Archive -Path (Join-Path $publish "*") -DestinationPath $package -CompressionLevel Optimal
}

# Formato do sha256sum: "<hash>  <arquivo>". O app lê os 64 primeiros caracteres.
$hash = (Get-FileHash $package -Algorithm SHA256).Hash.ToLowerInvariant()
$name = Split-Path $package -Leaf
[IO.File]::WriteAllText("$package.sha256", "$hash  $name`n", (New-Object System.Text.UTF8Encoding($false)))

# Assinatura Ed25519 (<instalador>.sig) e a conferência com a chave pública do app, como o app fará.
& $installerTool installer-sign --private $keyFull --file $package --version $Version
if ($LASTEXITCODE) { throw "A assinatura do instalador falhou (InstallerTool installer-sign, código $LASTEXITCODE)" }
& $installerTool installer-verify --file $package --version $Version
if ($LASTEXITCODE) { throw "O .sig não confere com a chave pública do app (InstallerTool installer-verify, código $LASTEXITCODE)" }

# Notas da release com o "Como instalar" (aviso do Windows sem certificado) e o SHA-256 já preenchidos.
$notes = Join-Path $artifacts "PitWallHUD-$Version-notas.md"
$template = [IO.File]::ReadAllText((Join-Path $root "installer\release-notes.md"))
$text = $template.Replace("{{FILE}}", $name).Replace("{{SHA256}}", $hash)
[IO.File]::WriteAllText($notes, $text, (New-Object System.Text.UTF8Encoding($false)))

$size = (Get-Item $package).Length / 1MB
Write-Host ("{0} ({1:0.0} MB)" -f $package, $size)
Write-Host "$package.sha256"
Write-Host "$package.sig"
Write-Host $notes
