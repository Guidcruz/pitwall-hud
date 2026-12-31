param([string]$Monitor = "2", [int]$Seconds = 600)
# Janela de jogo de mentira para testar o "Na tela do jogo" (L.20) sem o jogo: abre uma janela com o título
# "PitWallSimGame-sim" no meio da tela escolhida. Com PITWALL_SDK_SUFFIX=-sim, o conector procura essa janela em vez da
# do simulador (GameWindow.SimWindowTitle + o sufixo; o GameWindowTests confere o título). Junto com o tools/SdkSimulator
# (que faz o app ver o jogo "conectado"), o app acha a tela do jogo nela. Não abre o app, não fala com servidor nenhum.
# -Monitor: o número da tela na lista do app (1 = a principal, as outras da esquerda para a direita, como em
# Configurações › Tela dos overlays) ou o tamanho (5120x1440). Fecha sozinha depois de -Seconds, ou ao fechar a janela.
# Rodar: powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\fake-game.ps1 -Monitor 2
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
# Com a saída num arquivo (o game-screen.ps1), em UTF-8: na página de código do console, "até" saía "at‚".
if ([Console]::IsOutputRedirected) { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false) }
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class FakeGameDpi { [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v); }
"@
# Pixels físicos, como o app (PerMonitorV2): o retângulo da janela é o que o conector lê.
[FakeGameDpi]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$screens = @([System.Windows.Forms.Screen]::AllScreens | Sort-Object @{ Expression = { -not $_.Primary } }, @{ Expression = { $_.Bounds.X } }, @{ Expression = { $_.Bounds.Y } })
$chosen = $null
if ($Monitor -match '^\d+$') {
  $index = [int]$Monitor
  if ($index -ge 1 -and $index -le $screens.Count) { $chosen = $screens[$index - 1] }
} elseif ($Monitor -match '^(\d+)[xX×](\d+)$') {
  $mw = [int]$Matches[1]; $mh = [int]$Matches[2]
  $found = @($screens | Where-Object { $_.Bounds.Width -eq $mw -and $_.Bounds.Height -eq $mh })
  if ($found.Count -eq 1) { $chosen = $found[0] }
}
if (-not $chosen) { "-Monitor ${Monitor}: tela não encontrada (há $($screens.Count); use o número da lista do app ou um tamanho que só uma tenha)"; return }
$number = [Array]::IndexOf($screens, $chosen) + 1
$work = $chosen.WorkingArea
$w = [int]($work.Width * 0.6); $h = [int]($work.Height * 0.6)

$form = New-Object System.Windows.Forms.Form
$form.Text = "PitWallSimGame-sim"
$form.StartPosition = [System.Windows.Forms.FormStartPosition]::Manual
$form.Bounds = New-Object System.Drawing.Rectangle ([int]($work.X + ($work.Width - $w) / 2)), ([int]($work.Y + ($work.Height - $h) / 2)), $w, $h
$form.BackColor = [System.Drawing.Color]::FromArgb(24, 26, 31)
$form.ShowInTaskbar = $true
$label = New-Object System.Windows.Forms.Label
$label.Dock = [System.Windows.Forms.DockStyle]::Fill
$label.TextAlign = [System.Drawing.ContentAlignment]::MiddleCenter
$label.ForeColor = [System.Drawing.Color]::FromArgb(232, 234, 238)
$label.Font = New-Object System.Drawing.Font "Segoe UI", 20
$label.Text = "Jogo de mentira (tools\qa\fake-game.ps1)`nTela $number · $($chosen.Bounds.Width)×$($chosen.Bounds.Height)`nFecha sozinha em $Seconds s"
$form.Controls.Add($label)
$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = [Math]::Max(1, $Seconds) * 1000
$timer.Add_Tick({ $timer.Stop(); $form.Close() })
$timer.Start()
"janela 'PitWallSimGame-sim' na Tela $number ($($chosen.Bounds.Width)x$($chosen.Bounds.Height) em ($($chosen.Bounds.X),$($chosen.Bounds.Y))) por até $Seconds s"
[System.Windows.Forms.Application]::Run($form)
$timer.Dispose()
"janela fechada"
