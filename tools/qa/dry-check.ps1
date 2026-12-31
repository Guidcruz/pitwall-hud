param([string[]]$Files = @())
# Conferência a seco de roteiros .ps1 (L.6): não abre o app, o simulador, servidor nem janela, e não roda o roteiro.
# Para cada arquivo: erros do parser (ParseFile); variáveis com o nome de um parâmetro do script (o PowerShell não
# diferencia maiúsculas: um $s interno é o -S); funções repetidas; comandos que não são função do script nem comando do
# PowerShell; variáveis lidas e nunca atribuídas (erro de digitação); o C# dos Add-Type (here-string direta ou numa
# variável), compilado num PowerShell novo (só define tipos, nada roda); e o BOM de um arquivo com acento.
# Rodar: powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\dry-check.ps1 -Files tools\qa\app-screens.ps1,tools\qa\special-cases.ps1
# Sem -Files, confere todos os .ps1 desta pasta. No fim, "RESULTADO: OK" ou "RESULTADO: FALHOU (N)".
$here = $PSScriptRoot
$targets = @(if ($Files.Count -gt 0) { $Files | ForEach-Object { $_ -split ',' } | Where-Object { $_ } } else { Get-ChildItem -LiteralPath $here -Filter *.ps1 | ForEach-Object { $_.FullName } })
$automatic = @("_", "PSItem", "true", "false", "null", "Matches", "PSScriptRoot", "PSCommandPath", "args", "input",
  "LASTEXITCODE", "this", "Error", "Host", "PID", "PSVersionTable", "HOME", "MyInvocation", "ExecutionContext",
  "PSBoundParameters", "ErrorActionPreference", "ProgressPreference", "VerbosePreference", "sender", "EventArgs", "?")
$problems = 0
# O .ps1 que compila um bloco de C# num PowerShell novo (só ASCII: não precisa de BOM). Só define tipos; nada roda.
$probeScript = @'
param([string]$Source)
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, WindowsBase, UIAutomationClient, UIAutomationTypes
try {
  Add-Type -TypeDefinition ([IO.File]::ReadAllText($Source)) -ReferencedAssemblies @([System.Windows.Forms.Control].Assembly.Location, [System.Drawing.Point].Assembly.Location) -ErrorAction Stop
  "OK"
}
catch { "ERRO: " + $_.Exception.Message }
'@
function Bad([string]$text) { $script:problems++; "  PROBLEMA: $text" }

foreach ($file in $targets) {
  if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { ""; "=== $file"; Bad "arquivo não encontrado"; continue }
  $path = (Resolve-Path -LiteralPath $file).Path
  ""; "=== $path"
  $tokens = $null; $errors = $null
  $ast = [System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$errors)
  "erros de sintaxe: $($errors.Count)"
  foreach ($e in $errors) { Bad "linha $($e.Extent.StartLineNumber): $($e.Message)" }

  # Parâmetros do script e variáveis com o mesmo nome (sem diferenciar maiúsculas).
  $params = @(if ($ast.ParamBlock) { $ast.ParamBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath } })
  "parâmetros: $($params -join ', ')"
  $paramEnd = if ($ast.ParamBlock) { $ast.ParamBlock.Extent.EndOffset } else { 0 }
  $vars = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] }, $true))
  foreach ($v in $vars) {
    if ($v.VariablePath.IsDriveQualified) { continue }
    $name = $v.VariablePath.UserPath
    $plain = $name -replace '^(script|global|local|private):', ''
    foreach ($p in $params) {
      if ($plain -ine $p -or $v.Extent.StartOffset -lt $paramEnd) { continue }
      $assigned = $v.Parent -is [System.Management.Automation.Language.AssignmentStatementAst] -and $v.Parent.Left -eq $v
      $isFuncParam = $v.Parent -is [System.Management.Automation.Language.ParameterAst]
      $isForeach = $v.Parent -is [System.Management.Automation.Language.ForEachStatementAst]
      # O único uso aceito: ler o parâmetro com o mesmo nome, e o "if (-not $Root) { $Root = ... }" do começo.
      $rootDefault = $assigned -and $plain -ceq "Root" -and $v.Parent.Extent.Text -match '^\$Root = Split-Path'
      if (($name -cne $p -or $assigned -or $isFuncParam -or $isForeach) -and -not $rootDefault) {
        Bad "linha $($v.Extent.StartLineNumber): `$$name tem o nome do parâmetro -$p"
      }
    }
  }

  # Funções repetidas e comandos sem definição.
  $funcs = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true) | ForEach-Object { $_.Name })
  "funções: $($funcs.Count)"
  foreach ($d in @($funcs | Group-Object | Where-Object { $_.Count -gt 1 })) { Bad "função repetida: $($d.Name)" }
  $cmds = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true) | ForEach-Object { $_.GetCommandName() } | Where-Object { $_ } | Sort-Object -Unique)
  foreach ($c in $cmds) {
    if ($funcs -contains $c) { continue }
    if (-not (Get-Command $c -ErrorAction SilentlyContinue)) { Bad "comando sem definição: $c" }
  }

  # Variáveis lidas e nunca atribuídas no script (atribuição, foreach, parâmetro de função ou de scriptblock, ++/--).
  $assignedNames = New-Object System.Collections.Generic.HashSet[string]([StringComparer]::OrdinalIgnoreCase)
  foreach ($p in $params) { [void]$assignedNames.Add($p) }
  foreach ($n in $ast.FindAll({ param($x) $x -is [System.Management.Automation.Language.AssignmentStatementAst] }, $true)) {
    foreach ($left in @($n.Left.FindAll({ param($x) $x -is [System.Management.Automation.Language.VariableExpressionAst] }, $true))) {
      [void]$assignedNames.Add(($left.VariablePath.UserPath -replace '^(script|global|local|private):', ''))
    }
  }
  foreach ($n in $ast.FindAll({ param($x) $x -is [System.Management.Automation.Language.ForEachStatementAst] }, $true)) {
    [void]$assignedNames.Add($n.Variable.VariablePath.UserPath)
  }
  foreach ($n in $ast.FindAll({ param($x) $x -is [System.Management.Automation.Language.ParameterAst] }, $true)) {
    [void]$assignedNames.Add($n.Name.VariablePath.UserPath)
  }
  foreach ($n in $ast.FindAll({ param($x) $x -is [System.Management.Automation.Language.UnaryExpressionAst] -and $x.Child -is [System.Management.Automation.Language.VariableExpressionAst] }, $true)) {
    [void]$assignedNames.Add(($n.Child.VariablePath.UserPath -replace '^(script|global|local|private):', ''))
  }
  $unknown = @{}
  foreach ($v in $vars) {
    if ($v.VariablePath.IsDriveQualified) { continue }
    $plain = $v.VariablePath.UserPath -replace '^(script|global|local|private):', ''
    if ($automatic -contains $plain -or $assignedNames.Contains($plain)) { continue }
    if (-not $unknown.ContainsKey($plain)) { $unknown[$plain] = $v.Extent.StartLineNumber }
  }
  foreach ($k in $unknown.Keys) { Bad "linha $($unknown[$k]): `$$k é lida e nunca atribuída" }

  # C# dos Add-Type: o here-string dado direto ou a variável com -TypeDefinition.
  $sources = New-Object System.Collections.Generic.List[string]
  foreach ($cmd in $ast.FindAll({ param($x) $x -is [System.Management.Automation.Language.CommandAst] -and $x.GetCommandName() -eq "Add-Type" }, $true)) {
    $elems = @($cmd.CommandElements)
    for ($i = 1; $i -lt $elems.Count; $i++) {
      $el = $elems[$i]
      if ($el -is [System.Management.Automation.Language.CommandParameterAst]) {
        if ($el.ParameterName -ne "TypeDefinition") { $i++ }  # o valor do parâmetro (ex.: -AssemblyName X) fica de fora
        continue
      }
      if ($el -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $el.StringConstantType -match "HereString") { $sources.Add($el.Value); continue }
      if ($el -is [System.Management.Automation.Language.ExpandableStringExpressionAst] -and $el.StringConstantType -match "HereString") { $sources.Add($el.Value); continue }
      if ($el -is [System.Management.Automation.Language.VariableExpressionAst]) {
        $varName = $el.VariablePath.UserPath
        $def = $ast.FindAll({ param($x) $x -is [System.Management.Automation.Language.AssignmentStatementAst] -and $x.Left.Extent.Text -eq ('$' + $varName) }, $true) | Select-Object -First 1
        if ($def -and $def.Right.Expression -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $sources.Add($def.Right.Expression.Value) }
      }
    }
  }
  "C# embutido: $($sources.Count) bloco(s)"
  $n = 0
  foreach ($code in $sources) {
    $n++
    $tmp = Join-Path $env:TEMP ("pitwall-drycheck-" + [Guid]::NewGuid().ToString("N") + ".cs")
    $probeFile = Join-Path $env:TEMP ("pitwall-drycheck-" + [Guid]::NewGuid().ToString("N") + ".ps1")
    $text = ""
    try {
      [IO.File]::WriteAllText($tmp, $code, (New-Object System.Text.UTF8Encoding($false)))
      # O PowerShell novo roda um .ps1 temporário com -File e recebe o caminho do C# como parâmetro: o código não vai
      # na linha de comando (passado como texto, o PowerShell 5.1 tira as aspas duplas de dentro do argumento). Sem
      # janela, com 60 s de limite; passou disso, é fechado.
      [IO.File]::WriteAllText($probeFile, $probeScript, (New-Object System.Text.UTF8Encoding($false)))
      $psi = New-Object System.Diagnostics.ProcessStartInfo "powershell.exe"
      $psi.Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$probeFile`" -Source `"$tmp`""
      $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
      $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true
      $child = [Diagnostics.Process]::Start($psi)
      # O stderr do filho só traz o progresso de "preparando módulos" (CLIXML): é lido e fica de fora.
      $outTask = $child.StandardOutput.ReadToEndAsync()
      $errTask = $child.StandardError.ReadToEndAsync()
      if ($child.WaitForExit(60000)) { $text = $outTask.Result.Trim() }
      else { $child.Kill(); $child.WaitForExit(5000) | Out-Null; $text = "o PowerShell filho passou de 60 s e foi fechado" }
      $null = $errTask
    }
    catch { $text = "erro ao compilar: $($_.Exception.Message)" }
    finally { Remove-Item -LiteralPath $tmp, $probeFile -Force -ErrorAction SilentlyContinue }
    if ($text -eq "OK") { "  C# bloco $n compila" } else { Bad "C# bloco $n não compila: $text" }
  }

  # BOM: um .ps1 com acento sem BOM é lido como ANSI pelo PowerShell 5.1.
  $bytes = [IO.File]::ReadAllBytes($path)
  $hasBom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
  $nonAscii = @($bytes | Where-Object { $_ -gt 127 }).Count -gt 0
  if ($nonAscii -and -not $hasBom) { Bad "tem acento e não tem BOM (rode tools\qa\ensure-bom.ps1)" } else { "BOM: $(if ($hasBom) { 'sim' } else { 'não precisa' })" }
}
""
"RESULTADO: $(if ($problems -eq 0) { 'OK' } else { "FALHOU ($problems)" }) · $($targets.Count) arquivo(s)"
