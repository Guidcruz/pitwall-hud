# Confere a divisão do docs/08: toda linha com conteúdo do arquivo original (como está no git,
# no commit indicado) precisa aparecer, igual, em pelo menos um dos arquivos novos.
# Não muda nada. Sai com 1 se faltar alguma linha que não seja título.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File tools\migracao\check-split.ps1 `
#        -Commit main -Original docs/08-roadmap-etapas.md `
#        -Novos docs/roadmap.md,docs/decisoes.md,docs/diario
param(
  [string]$Commit = "main",
  [string]$Original = "docs/08-roadmap-etapas.md",
  [string[]]$Novos = @("docs/roadmap.md", "docs/decisoes.md", "docs/diario")
)

$utf8 = New-Object System.Text.UTF8Encoding($false)
$psi = New-Object System.Diagnostics.ProcessStartInfo("git", "show ${Commit}:$Original")
$psi.RedirectStandardOutput = $true; $psi.UseShellExecute = $false
$psi.StandardOutputEncoding = $utf8
$p = [System.Diagnostics.Process]::Start($psi)
$orig = $p.StandardOutput.ReadToEnd(); $p.WaitForExit()
if ($p.ExitCode -ne 0) { Write-Error "git show ${Commit}:$Original falhou"; exit 2 }

$destino = New-Object 'System.Collections.Generic.HashSet[string]'
foreach ($n in $Novos) {
  $arquivos = if (Test-Path $n -PathType Container) { Get-ChildItem $n -Filter *.md -Recurse -File } else { Get-Item $n }
  foreach ($a in $arquivos) {
    foreach ($l in [System.IO.File]::ReadAllLines($a.FullName, $utf8)) { [void]$destino.Add($l.Trim()) }
  }
}

$faltam = @(); $titulos = @(); $total = 0
foreach ($l in ($orig -split "`r?`n")) {
  $t = $l.Trim()
  if ($t -eq "" -or $t -match '^(-{3,}|\*{3,}|\|[\s\-:|]+\|)$') { continue }
  $total++
  if ($destino.Contains($t)) { continue }
  if ($t -match '^#{1,6}\s') { $titulos += $t } else { $faltam += $t }
}

Write-Host "Linhas com conteúdo no original: $total"
Write-Host "Títulos que mudaram ou sumiram (confira se foi de propósito): $($titulos.Count)"
$titulos | ForEach-Object { Write-Host "  T  $_" }
Write-Host "Linhas que não estão em nenhum arquivo novo: $($faltam.Count)"
$faltam | ForEach-Object { Write-Host "  !  $_" }
if ($faltam.Count -gt 0) { exit 1 }
Write-Host "OK: nenhuma linha se perdeu."
