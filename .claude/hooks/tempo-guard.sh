#!/usr/bin/env bash
# Uso: bash .claude/hooks/tempo-guard.sh [-n <rodadas>] <hook1> [<hook2> ...]
#
# O tempo do hook (versionado nos furos 5; antes ficava no scratchpad de cada etapa). Não é chamado pelo guard.sh nem
# pela bateria. Para cada comando, a média de N chamadas (padrão 10; os grandes, uma só) de cada hook, lado a lado,
# num repositório temporário numa branch de trabalho. Só alimenta os hooks com JSON. A máquina precisa estar parada:
# o ruído chega a 300 ms (nota dos furos 4). Para pegar o hook de uma versão: git show <ref>:.claude/hooks/guard.sh > x.sh
NR=10; [[ "${1-}" == -n ]] && { NR="$2"; shift 2; }
(( $# > 0 )) || { sed -n '2p' "$0" >&2; exit 1; }
HOOKS=(); for h in "$@"; do [[ -f "$h" ]] || { echo "hook não encontrado: $h" >&2; exit 1; }; [[ "$h" == /* || "$h" =~ ^[A-Za-z]: ]] || h="$PWD/$h"; HOOKS+=("$h"); done
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT
cd "$TMP" || exit 1
git init -q -b main . && git -c user.email=t@t -c user.name=t commit -q --allow-empty -m init
git switch -q -c etapa/x
NL=$'\n'; SQ="'"; BT='`'
long='$out = Join-Path $env:TEMP "x"; '
for i in $(seq 1 40); do long+='Write-Output "linha '"$i"' $($i * 2) $(Get-Date -Format HH:mm)"; $a'"$i"' = $(Get-Item $out).Length; '; done
hd="git commit -F - <<${SQ}EOF${SQ}${NL}Corrige o texto (pt-BR)${NL}${NL}Corpo com ${BT}crase${BT} e ${SQ}aspas${SQ}.${NL}${NL}Co-Authored-By: X <x@y>${NL}EOF"
amp='git add -A && git commit -m "Ajusta o texto" && git log --oneline -3'
loop='for f in src/*.cs; do if [ -f "$f" ]; then wc -l "$f"; fi; done'
# Os grandes da revisão dos furos 4: dotnet run; echo + 400 palavras de {a,b}⁹ (18 KB) e 200 palavras de 64 { sem fechar
# (51 KB, as chaves que não fecham)
W9=""; for i in 1 2 3 4 5 6 7 8 9; do W9+='{a,b}'; done
big18="dotnet run; echo"; for i in $(seq 1 400); do big18+=" $W9"; done
B64=""; for i in $(seq 1 64); do B64+='{'; done; B64+="a,"; for i in $(seq 1 190); do B64+='b'; done
big51="echo"; for i in $(seq 1 200); do big51+=" $B64"; done
cmds=('git status' 'git commit -m "Ajusta o texto (pt-BR)"' 'PITWALL_DATA_DIR=$(mktemp -d) PITWALL_UPDATE_URL=http://127.0.0.1:1/releases PITWALL_SDK_SUFFIX=-sim dotnet run --project src/PitWall.App -- --debug' "$long" "$hd" "$amp" "$loop" "$big18" "$big51")
tools=(Bash PowerShell PowerShell PowerShell Bash Bash Bash Bash Bash)
names=('git status (Bash)' 'git commit -m' 'app com $(mktemp -d)' "PowerShell longo (${#long} caracteres)" 'commit com heredoc (Bash)' 'add && commit && log (Bash)' 'for/if/do (Bash)' "dotnet run; echo {a,b}⁹ ($(( ${#big18} / 1024 )) KB, 1 vez)" "echo { sem fechar ($(( ${#big51} / 1024 )) KB, 1 vez)")
printf '%-44s' 'comando'; for h in "${HOOKS[@]}"; do printf '  %12.12s' "$(basename "$h")"; done; echo
for k in "${!cmds[@]}"; do
  c="${cmds[k]}"; json="${c//\\/\\\\}"; json="${json//\"/\\\"}"; json="${json//$NL/\\n}"
  n=$NR; (( ${#c} > 4096 )) && n=1
  printf '%-44s' "${names[k]}"
  for h in "${HOOKS[@]}"; do
    s=$(date +%s%N)
    for (( r=0; r<n; r++ )); do printf '{"tool_name":"%s","tool_input":{"command":"%s"}}' "${tools[k]}" "$json" | timeout 120 bash "$h" >/dev/null 2>&1; done
    e=$(date +%s%N); printf '  %9d ms' $(( (e-s)/1000000/n ))
  done
  echo
done
