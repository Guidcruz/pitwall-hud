# Garante UTF-8 com BOM nos .ps1 do repositório que têm caracteres fora do ASCII.
# A ferramenta Write do Claude Code grava sem BOM, e o PowerShell 5.1 lê acento errado sem ele.
# Um arquivo que NÃO é UTF-8 válido (por exemplo, gravado pelo Set-Content do 5.1 em ANSI) não é
# convertido: converter trocaria os acentos por "?" sem volta. Ele é listado para conserto à mão.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\ensure-bom.ps1 [-Check]
param([switch]$Check)

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$utf8Bom = New-Object System.Text.UTF8Encoding($true)
$strict = New-Object System.Text.UTF8Encoding($false, $true)   # lança exceção em byte inválido
$semBom = @(); $invalidos = @()

Get-ChildItem -Path $root -Filter *.ps1 -Recurse -File |
  Where-Object { $_.FullName -notmatch '\\(bin|obj|artifacts|\.git)\\' } |
  ForEach-Object {
    $bytes = [System.IO.File]::ReadAllBytes($_.FullName)
    $temBom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $temNaoAscii = $false
    foreach ($b in $bytes) { if ($b -gt 0x7F) { $temNaoAscii = $true; break } }
    if (-not $temNaoAscii -or $temBom) { return }
    try { $texto = $strict.GetString($bytes) }
    catch { $invalidos += $_.FullName; return }
    $semBom += $_.FullName
    if (-not $Check) {
      [System.IO.File]::WriteAllText($_.FullName, $texto, $utf8Bom)
      Write-Host "BOM adicionado: $($_.FullName)"
    }
  }

if ($invalidos.Count -gt 0) {
  Write-Warning ("Não são UTF-8 válido (provavelmente ANSI); não mexi. Conserte à mão:`n" + ($invalidos -join "`n"))
}
if ($Check -and ($semBom.Count -gt 0 -or $invalidos.Count -gt 0)) {
  Write-Error ("Sem BOM com acento:`n" + ($semBom -join "`n"))
  exit 1
}
if ($invalidos.Count -gt 0) { exit 1 }
Write-Host "OK: $($semBom.Count) arquivo(s) $(if ($Check) {'sem BOM'} else {'corrigido(s)'})."
