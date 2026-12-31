# Copia YAMLs do SessionInfo gravados numa corrida (.sessionN.yaml) trocando nomes e IDs por valores inventados,
# de forma consistente entre os arquivos, para virarem dados de teste. Só lê a pasta de origem.
#
# Troca: UserName e TeamName (todos, também os da IA), AbbrevName e Initials, UserID / DriverUserID / CustID,
# TeamID, os IDs da corrida (SubSessionID, SessionID, SeasonID, SeriesID, LeagueID, LeagueSeasonID: numa sessão
# online eles identificam a corrida; 0 e 1 ficam, como numa corrida offline contra a IA), e os desenhos de carro,
# capacete e macacão. O piloto humano (CarIsAI: 0, fora o pace car) recebe um nome
# com apóstrofo e uma equipe com ':' e '#', para os testes cobrirem as aspas dos textos livres.
# No fim confere que nenhum nome nem ID original sobrou em nenhum arquivo; se sobrar, apaga as cópias e falha.
#
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\anonymize-session-yaml.ps1 `
#        -Source <pasta com os .yaml> -Destination <pasta de saída> [-Prefix oulton]

param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Destination,
    [string]$Prefix = 'session'
)

$ErrorActionPreference = 'Stop'
$latin1 = [Text.Encoding]::GetEncoding(28591)
$files = Get-ChildItem -LiteralPath $Source -Filter '*.session*.yaml' | Sort-Object Name
if ($files.Count -eq 0) { throw "Nenhum .sessionN.yaml em $Source" }

$names = @{}; $userIds = @{}; $teamIds = @{}; $eventIds = @{}
$originals = New-Object System.Collections.Generic.HashSet[string]   # nomes
$originalIds = New-Object System.Collections.Generic.HashSet[string]

function Get-HumanName([string]$text) {
    # O piloto humano: o bloco do Drivers com CarIsAI: 0 e CarIsPaceCar: 0.
    $blocks = [regex]::Split($text, '(?m)^ - CarIdx: ')
    foreach ($b in $blocks) {
        if ($b -match '(?m)^   CarIsAI: 0\s*$' -and $b -match '(?m)^   CarIsPaceCar: 0\s*$' -and $b -match '(?m)^   UserName: (.*?)\s*$') {
            return $Matches[1]
        }
    }
    return $null
}

function Map-Name([string]$name, [string]$human) {
    if ($name -eq '' -or $name -eq 'Pace Car') { return $name }
    if (-not $names.ContainsKey($name)) {
        if ($name -eq $human) { $names[$name] = "Jogador D'Teste" }
        else { $names[$name] = ('Piloto {0:00}' -f ($names.Count + 1)) }
        [void]$originals.Add($name)
    }
    return $names[$name]
}

function Map-Id([hashtable]$map, [string]$id, [int]$base) {
    if ($id -match '^-?[01]$' -or $id -eq '-1') { return $id }
    if (-not $map.ContainsKey($id)) { $map[$id] = [string]($base + $map.Count + 1); [void]$originalIds.Add($id) }
    return $map[$id]
}

New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$written = @()
foreach ($file in $files) {
    $text = $latin1.GetString([IO.File]::ReadAllBytes($file.FullName))
    $human = Get-HumanName $text
    $out = New-Object System.Text.StringBuilder
    $humanTeam = $false
    foreach ($line in $text -split "`n") {
        $l = $line.TrimEnd("`r")
        if ($l -match '^(\s*-?\s*)(UserName|TeamName|AbbrevName|Initials):(\s?)(.*?)(\s*)$') {
            $pre = $Matches[1]; $key = $Matches[2]; $sp = $Matches[3]; $val = $Matches[4]; $post = $Matches[5]
            if ($key -eq 'UserName') { $humanTeam = ($val -eq $human) }
            if ($val -ne '') {
                if ($key -eq 'TeamName' -and $humanTeam) { [void]$originals.Add($val); $val = 'Equipe: Teste #1' }
                elseif ($key -in 'UserName', 'TeamName') { $val = Map-Name $val $human }
                else { [void]$originals.Add($val); $val = 'PT' }
            }
            $l = "$pre${key}:$sp$val$post"
        }
        elseif ($l -match '^(\s*-?\s*)(UserID|DriverUserID|CustID):(\s+)(-?\d+)(\s*)$') {
            $l = $Matches[1] + $Matches[2] + ':' + $Matches[3] + (Map-Id $userIds $Matches[4] 100000) + $Matches[5]
        }
        elseif ($l -match '^(\s*-?\s*)(TeamID):(\s+)(-?\d+)(\s*)$') {
            $l = $Matches[1] + $Matches[2] + ':' + $Matches[3] + (Map-Id $teamIds $Matches[4] 9000) + $Matches[5]
        }
        elseif ($l -match '^(\s*-?\s*)(SubSessionID|SessionID|SeasonID|SeriesID|LeagueID|LeagueSeasonID):(\s+)(-?\d+)(\s*)$') {
            $l = $Matches[1] + $Matches[2] + ':' + $Matches[3] + (Map-Id $eventIds $Matches[4] 70000000) + $Matches[5]
        }
        elseif ($l -match '^(\s*-?\s*)(CarDesignStr|HelmetDesignStr|SuitDesignStr|CarNumberDesignStr):\s') {
            $l = $Matches[1] + $Matches[2] + ': 0,ffffff,ffffff,ffffff'
        }
        [void]$out.Append($l).Append("`n")
    }
    $result = $out.ToString()
    # O split deixa uma linha vazia a mais no fim; o original termina em "...\n".
    if ($result.EndsWith("`n`n")) { $result = $result.Substring(0, $result.Length - 1) }
    $num = [regex]::Match($file.Name, 'session(\d+)\.yaml$').Groups[1].Value
    $target = Join-Path $Destination ("$Prefix-session$num.yaml")
    [IO.File]::WriteAllBytes($target, $latin1.GetBytes($result))
    $written += $target
}

# Conferência: nenhum nome original em lugar nenhum das cópias (palavra inteira; e cada parte do nome com 4 letras
# ou mais, como o sobrenome sozinho), e nenhum ID original numa linha de ID (um ID curto, como o TeamID 18, aparece
# em qualquer número, então os IDs longos, de 5 dígitos ou mais, são procurados em qualquer lugar).
$leaks = @()
$words = New-Object System.Collections.Generic.HashSet[string]
foreach ($o in $originals) {
    if ($o.Length -ge 2) { [void]$words.Add($o) }
    foreach ($part in ($o -split '[\s,.]+')) { if ($part.Length -ge 4) { [void]$words.Add($part) } }
}
foreach ($target in $written) {
    $text = $latin1.GetString([IO.File]::ReadAllBytes($target))
    $name = [IO.Path]::GetFileName($target)
    foreach ($w in $words) {
        if ($text -match ('(?<![\w])' + [regex]::Escape($w) + '(?![\w])')) { $leaks += "${name}: $w" }
    }
    foreach ($id in $originalIds) {
        $pattern = if ($id.Length -ge 5) { '(?<![\w])' + [regex]::Escape($id) + '(?![\w])' }
                   else { '(?m)^\s*-?\s*(UserID|DriverUserID|CustID|TeamID):\s+' + [regex]::Escape($id) + '\s*$' }
        if ($text -match $pattern) { $leaks += "${name}: ID $id" }
    }
}
if ($leaks.Count -gt 0) {
    $written | ForEach-Object { Remove-Item -LiteralPath $_ -Force }
    throw ("Sobrou valor original nas cópias (apagadas): " + (($leaks | Select-Object -First 5) -join '; '))
}
Write-Output ("{0} arquivo(s); {1} nome(s), {2} UserID(s), {3} TeamID(s), {4} ID(s) da corrida trocados; nada original sobrou." -f `
    $written.Count, $names.Count, $userIds.Count, $teamIds.Count, $eventIds.Count)
