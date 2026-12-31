#!/usr/bin/env bash
# Uso: bash .claude/hooks/cmp-guard.sh [-m marcas|nl|b] [-b <branch>] <sondas> <hook1> [<hook2> ...]
#      bash .claude/hooks/cmp-guard.sh --motivo <sondas> <hook>
#      bash .claude/hooks/cmp-guard.sh --resumo <saída1.out> [<saída2.out> ...]
#
# O comparador das etapas do hook (versionado nos furos 5; antes ficava no scratchpad de cada etapa). Não é chamado
# pelo guard.sh nem pela bateria: é para quem mexe no hook conferir que nada que a main nega ou pergunta fica mais
# solto. Só alimenta os hooks com JSON, num repositório temporário (nada do comando conferido roda).
#
# Compare: cada sonda passa por todos os hooks, e a linha de saída traz a decisão de cada um, na ordem, e as marcas
# contra o ÚLTIMO (o conferido): DIFi (difere do hook i, contando de 0), SOLTA-VS-i (mais solto que o hook i: é o que
# não pode aparecer contra a main) e ERRO. Para pegar o hook de uma versão: git show <ref>:.claude/hooks/guard.sh > x.sh
#
# Sondas: uma por linha, "Ferramenta<TAB>comando" (Bash, PowerShell ou outra palavra: sem o campo da ferramenta no
# JSON, o hook lê pelos dois shells). Linhas vazias e começadas por # ficam de fora.
#   -m marcas (padrão): no comando, @NL@ é a quebra de linha, @TAB@ o tab, @SQ@ e @DQ@ as aspas, @BSL@ a \, @CR@ o \r
#      do JSON e @Uxxxx@ o escape \uxxxx do JSON. As pastas: @MAIN@ (o repositório, na main), @WT@ (worktree na
#      etapa/wt), @AJ@ (worktree na ajuste/aj), @SEM@ (worktree com o HEAD solto), @N@ (worktree aninhado em
#      @MAIN@/.claude/worktrees/n, na etapa/n), @OUT@ (outro repositório) e as formas do Windows @MAINW@, @WTW@, @NW@.
#      A sessão (o cwd do JSON) é o @MAIN@; com @SESS=WT@ no começo do comando, é o @WT@.
#   -m nl: <NL> é a quebra de linha (as sondas antigas, rev-probes-all, rev3-* e afins).
#   -m b: o comando passa pelo printf %b (\r, \v, \xHH; as sondas hf3/p-*).
#   -b <branch>: o repositório da sessão é trocado para essa branch antes (as sondas que pedem uma branch de trabalho).
# --motivo: a decisão e o motivo (a primeira linha do stderr, ou o motivo do ask) de um hook para cada sonda.
# --resumo: conferências, sondas distintas, transições do primeiro hook para o último, soltas e erros.

if [[ "${1-}" == --resumo ]]; then
  shift
  cat "$@" | awk '
    function flush() { if (rec!="") { n++; key=rec; sub(/ \|[^|]*$/, "", key); sub(/^((allow|ask|deny|erro[0-9]+) )+\[/, "[", key); gsub(/sess=[a-z]+ /, "", key)
        if (!(key in seen)) { seen[key]=1; d++ }
        split(rec, p, " "); last=""; for (i=1; i<=length(p); i++) { if (p[i] ~ /^\[/) break; last=p[i] }
        if (rec ~ /DIF0/) { t[p[1] "->" last]++; if (!(key in dseen)) { dseen[key]=1; dd++; td[p[1] "->" last]++ } }
        if (rec ~ /SOLTA/) s++; if (rec ~ /ERRO|erro[0-9]/) e++ } rec="" }
    /^((allow|ask|deny|erro[0-9]+) )+\[/ { flush(); rec=$0; next }
    { rec=rec "\n" $0 }
    END { flush(); printf "conferencias %d, sondas distintas %d, soltas %d, erros %d\n", n, d, s+0, e+0
          printf "diferentes do primeiro (conferencias): "; for (k in t) printf "%s %d  ", k, t[k]; print ""
          printf "diferentes do primeiro (sondas distintas %d): ", dd; for (k in td) printf "%s %d  ", k, td[k]; print "" }'
  exit 0
fi

MODE=compare; [[ "${1-}" == --motivo ]] && { MODE=motivo; shift; }
FMT=marcas; BRN=main
while [[ "${1-}" == -m || "${1-}" == -b ]]; do
  case "$1" in -m) FMT="$2";; -b) BRN="$2";; esac
  shift 2
done
PF="${1-}"; shift || true; HOOKS=("$@"); NH=${#HOOKS[@]}
if [[ -z "$PF" || ! -f "$PF" ]] || (( NH == 0 )); then sed -n '2,4p' "$0" >&2; exit 1; fi
for h in "${HOOKS[@]}"; do [[ -f "$h" ]] || { echo "hook não encontrado: $h" >&2; exit 1; }; done
PF="$(cd "$(dirname "$PF")" && pwd)/$(basename "$PF")"
for i in "${!HOOKS[@]}"; do h="${HOOKS[i]}"; [[ "$h" == /* || "$h" =~ ^[A-Za-z]: ]] || HOOKS[i]="$PWD/$h"; done

TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT
M="$TMP/m"; mkdir -p "$M"; cd "$M" || exit 1
git init -q -b main . && git -c user.email=t@t -c user.name=t commit -q --allow-empty -m init
git remote add origin https://github.com/Guidcruz/pitwall-hud.git
git worktree add -q "$TMP/wt" -b etapa/wt
git worktree add -q "$TMP/aj" -b ajuste/aj
git worktree add -q "$TMP/sem" --detach
mkdir -p "$M/.claude/worktrees"; git worktree add -q "$M/.claude/worktrees/n" -b etapa/n
mkdir -p "$TMP/wt/sub"
git init -q -b main "$TMP/out"; git -C "$TMP/out" -c user.email=t@t -c user.name=t commit -q --allow-empty -m i
git -C "$TMP/out" remote add origin https://example.invalid/x.git
[[ "$BRN" != main ]] && git switch -q -c "$BRN"
WT="$TMP/wt"; WTW="$(cygpath -w "$WT")"; MW="$(cygpath -w "$M")"; AJ="$TMP/aj"; N="$M/.claude/worktrees/n"; NW="$(cygpath -w "$N")"
BS="$(printf '%b' '\0134')"; DQ='"'; NL=$'\n'; SQ="$(printf '%b' '\047')"

to_json() {   # $1 = comando; REPLY = o texto do campo "command", com os escapes do JSON
  local j="$1"
  j="${j//"$BS"/"$BS$BS"}"; j="${j//"$DQ"/"$BS$DQ"}"; j="${j//"$NL"/"${BS}n"}"; j="${j//$'\t'/"${BS}t"}"
  j="${j//$'\r'/"${BS}r"}"; j="${j//$'\v'/"${BS}u000b"}"; j="${j//$'\f'/"${BS}f"}"; j="${j//@CR@/${BS}r}"
  while [[ "$j" =~ @U([0-9A-Fa-f]{4})@ ]]; do j="${j//"${BASH_REMATCH[0]}"/"${BS}u${BASH_REMATCH[1]}"}"; done
  REPLY="$j"
}
one() {   # $1 = hook, $2 = ferramenta, $3 = comando, $4 = cwd; a decisão (allow|ask|deny|erroN) e o motivo em $TMP/why
  local hook="$1" tool="$2" c="$3" cw="$4" out code cwj
  to_json "$c"; cwj="${cw//"$BS"/"$BS$BS"}"
  out="$(printf '{"tool_name":"%s","cwd":"%s","tool_input":{"command":"%s"}}' "$tool" "$cwj" "$REPLY" | timeout 15 bash "$hook" 2>"$TMP/err")"; code=$?
  # o motivo inteiro, sem corte: um "Também:" depois de um motivo longo é justamente o que o --motivo confere
  if (( code == 2 )); then echo deny; head -1 "$TMP/err" > "$TMP/why"
  elif [[ "$out" == *'"ask"'* ]]; then echo ask; printf '%s' "$out" | sed 's/.*Reason":"//; s/"}}$//' > "$TMP/why"
  elif (( code == 0 )); then echo allow; : > "$TMP/why"
  else echo "erro$code"; head -1 "$TMP/err" > "$TMP/why"; fi
}
rank() { case "$1" in allow) echo 0;; ask) echo 1;; deny) echo 2;; *) echo 3;; esac; }

while IFS=$'\t' read -r tool c; do
  [[ -z "$tool" || "$tool" == "#"* || -z "$c" ]] && continue
  cw="$M"; if [[ "$c" == "@SESS=WT@"* ]]; then cw="$WT"; c="${c#@SESS=WT@}"; fi
  case "$FMT" in
    nl) c="${c//<NL>/$NL}";;
    b) c="$(printf '%b' "$c")";;
    *)
      c="${c//@WTW@/$WTW}"; c="${c//@WT@/$WT}"; c="${c//@MAINW@/$MW}"; c="${c//@MAIN@/$M}"; c="${c//@AJ@/$AJ}"; c="${c//@SEM@/$TMP/sem}"
      c="${c//@NW@/$NW}"; c="${c//@N@/$N}"; c="${c//@OUT@/$TMP/out}"; c="${c//@TAB@/$'\t'}"; c="${c//@NL@/$NL}"
      c="${c//@SQ@/$SQ}"; c="${c//@DQ@/$DQ}"; c="${c//@BSL@/$BS}";;
  esac
  if [[ "$MODE" == motivo ]]; then
    d="$(one "${HOOKS[0]}" "$tool" "$c" "$cw")"
    printf '%-5s %s\n      [%s] %s\n' "$d" "$(cat "$TMP/why")" "$tool" "${c//$NL/⏎}"
    continue
  fi
  res=(); for h in "${HOOKS[@]}"; do res+=("$(one "$h" "$tool" "$c" "$cw")"); done
  b="${res[NH-1]}"; flag=""
  for (( i=0; i<NH-1; i++ )); do
    [[ "${res[i]}" != "$b" ]] && flag+=" DIF$i"
    (( $(rank "$b") < $(rank "${res[i]}") )) && flag+=" SOLTA-VS-$i"
  done
  [[ "$b" == erro* ]] && flag+=" ERRO"
  printf '%s [%s] sess=%s %s |%s\n' "${res[*]}" "$tool" "${cw##*/}" "${c//$TMP/T}" "$flag"
done < "$PF"
