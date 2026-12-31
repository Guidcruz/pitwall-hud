#!/usr/bin/env bash
# Hook PreToolUse das ferramentas Bash e PowerShell do Claude Code (PitWall HUD), versão 3.
#
# Onde mora: a cópia que RODA fica em .git/pitwall-guard.sh (fora da árvore de trabalho, para valer
# em qualquer branch); esta, em .claude/hooks/, é a versionada. Mudou esta, o Guilherme reinstala:
#   cp .claude/hooks/guard.sh .git/pitwall-guard.sh
#
# O que faz: junta as linhas continuadas (\ e `), tira os heredocs e o texto entre aspas (mensagens
# de commit não disparam nada), separa em comandos (; && || | ( ) { } e quebras de linha) e olha só
# o PROGRAMA de cada comando e os argumentos dele. Os redirecionamentos (> >> 2>&1 2>/dev/null 2>$null
# < ...) nunca viram argumento; o alvo de cada um é conferido à parte (travas, pasta de dados real,
# chaves). Recursivo em powershell -Command (ou implícito), bash -c/-lc, cmd /c, iex e no texto literal
# entregue por pipe a um interpretador (echo "..." | bash). Quando o nome do programa, como o Windows ou o
# PowerShell o leem, é outro (git.cmd, g`it), uma segunda passada confere com esse nome e só nega. O comando
# inteiro é conferido em até três leituras, e vale a mais fechada (ver o fim do arquivo): a da main, a do
# PowerShell (o CR e os espaços Unicode) e a fiel, que lê como o shell de cada nível lê (a palavra NOME=valor e o
# $(…) no prefixo; as aspas, os comentários, os heredocs e here-strings; no bash, a crase, as chaves e o ${X:-…}).
# Furos 5: as conferências a mais (só negam ou perguntam, com o estado devolvido) da palavra reservada do bash, da
# leitura certa do env, do git saindo da pasta de um cd, da variante com o ${…} e o $(…) inteiros e da passada dos
# heredocs (o tab de verdade no <<-, e o corpo que espera a aspa); os roteiros do comparador ficam ao lado da bateria.
# Furos 6 (auditoria de 2026-11-23, decisão 19): o rm de um caminho que começa com / (o /c/… do Git Bash), o gh api de
# escrita no merge, nas refs, na proteção e no próprio repositório (qualquer um), e o .ps1 fora do tools/qa que cita o
# app (o hook lê o arquivo e aplica a regra do app aberto direto). Segunda parte: a mesma leitura para o roteiro do bash
# (.sh) e do cmd (.cmd, .bat), e o gh api de escrita também ao criar PR, fechar ou reabrir PR e renomear branch.
#
# Decisões:  exit 2              = bloqueia (o stderr volta para o Claude como motivo)
#            JSON "ask" + exit 0 = pergunta ao Guilherme (é o "pode rodar")
#            exit 0              = passa (as regras do settings.json ainda valem)
# Falha fechada: qualquer erro interno bloqueia. O trap de ERR pega os comandos que falham; o de
# EXIT, o resto (o "unbound variable" do set -u sai do bash sem passar pelo ERR): toda saída que
# não é 0 nem 2 vira 2.
#
# É uma trava de apoio, não uma fronteira de segurança: casa pelo texto do comando. As outras
# camadas são o CLAUDE.md, o settings.json e o .githooks/pre-push.
# Modelo de ameaça: a trava pega o engano e o atalho de um agente, não um agente que monte um
# comando de propósito para burlá-la. Contra isso, as camadas são o CLAUDE.md, os portões
# (revisor, testador, auditor) e o Guilherme.
# Só bash, sem jq nem python (Git Bash do Windows). Testes: .claude/hooks/test-guard.sh

set -u
# Bash 5.2+: com o patsub_replacement ligado (padrão no Git Bash 5.3), o & no texto de troca de
# ${x/a/b} vira o próprio padrão; um "a & b" no comando dava laço infinito ou erro. Desligado, vale
# para todas as trocas do arquivo.
shopt -u patsub_replacement 2>/dev/null || true
trap 'echo "BLOQUEADO: o hook guard.sh teve um erro interno (linha $LINENO); por segurança o comando não roda." >&2; exit 2' ERR
trap 'rc=$?; if (( rc != 0 && rc != 2 )); then echo "BLOQUEADO: erro interno do hook guard.sh (saída $rc); por segurança o comando não roda." >&2; exit 2; fi' EXIT
# Só para a bateria provar a falha fechada: força um "unbound variable". Vem do ambiente do processo
# do hook (o Claude Code o abre), não do comando conferido; e o efeito é só bloquear.
if [[ "${PITWALL_GUARD_SELFTEST-}" == "unbound" ]]; then unset PITWALL_GUARD_NAO_EXISTE; : "$PITWALL_GUARD_NAO_EXISTE"; fi

# O repositório público. Desde o GR-020 (Guilherme, 19/12/2026: "pode mudar as regras do PitWall como descrito") ele é
# também o repositório do código: o push e o merge do PR passam a ser lá, e o privado antigo é arquivado. Continua
# negada toda escrita nele pela API (gh api e curl com método que não é GET): as releases são de onde o app se atualiza
# (publicar é do Guilherme), o /contents grava direto na main sem PR, e as regras de proteção, as chaves de deploy, os
# colaboradores, os webhooks e as permissões do Actions são do Guilherme (revisão do GR-020.8, DEVE 1). PR, comentário,
# etiqueta e merge vão pelos subcomandos gh pr/gh label. A escrita por repositories/<id> (o mesmo repositório pelo número)
# é negada em qualquer um. O GitHub não diferencia maiúsculas no dono nem no nome (GUIDCRUZ/PITWALL-HUD é o público):
# estas duas são comparadas com o texto em minúsculas.
PUBLIC_REPO_LC_RE='(^|[/:])guidcruz/pitwall-hud(\.git)?/?$'
# O mesmo, sem os espaços das pontas (GH_REPO=" Guidcruz/pitwall-hud": o gh tira o espaço, e a âncora não pegava)
is_public_repo() {   # $1 = repositório ou URL; 0 = é o público
  local r="${1,,}"
  r="${r#"${r%%[![:space:]]*}"}"; r="${r%"${r##*[![:space:]]}"}"
  [[ "$r" =~ $PUBLIC_REPO_LC_RE ]]
}
PUBLIC_API_LC_RE='(^|/)(repos/guidcruz/pitwall-hud|repositories/[0-9]+)(/|$|\?)'
# Os caminhos do gh api em que a escrita (método que não é GET) é negada em qualquer repositório (furos 6, R7), já em
# minúsculas, sem a / do começo e do fim, sem o https://api.github.com e sem o ?…: o merge do PR, as refs (git/refs e
# git/ref), o merge de branches, a proteção de branch e o próprio repositório (sem sub-caminho).
# Revisão do b50edf1 (DEVE 4): também o /transfer (passa o repositório para outro dono).
RE_GH_API_GUARDED='^repos/[^/]+/[^/]+(/pulls/[^/]+/merge|/git/refs?(/.*)?|/merges|/branches/.+/protection(/.*)?|/transfer)?$'
REAL_DATA_RE='[Oo]ne[Dd]rive[\\/]+[Dd]ocumentos[\\/]+[Pp]it[Ww]all[Hh][Uu][Dd]([\\/]|$)'
SECRET_RE='([Pp]it[Ww]all[Hh][Uu][Dd]-(dev|prod|release)|(^|[\\/])\.env($|\.[A-Za-z0-9_-]+$)|\.pem$|\.key$)'
ENV_EXAMPLE_RE='\.env\.example$'
GUARD_FILES_RE='(pitwall-guard\.sh|[\\/]\.claude[\\/]+settings(\.local)?\.json|[\\/]\.claude[\\/]+hooks[\\/]|[\\/]\.githooks[\\/]|^\.claude[\\/]+settings|^\.claude[\\/]+hooks|^\.githooks|(^|[\\/])\.git[\\/]+config$|(^|[\\/~])\.gitconfig$|[\\/]\.config[\\/]+git[\\/]+config$)'
# comparado em minúsculas. Furos 6 (NIT 6 da revisão do b50edf1): temp, tmp e scratchpad só como parte inteira do
# caminho, ou depois do $, %, { ou : de uma variável ($env:TEMP, $TMPDIR, %TEMP%); antes casava em qualquer lugar
# (src/Templates). O caminho com .. é conferido também normalizado (…/Temp/../../proj não é temporário): is_temp_path.
TEMP_RE='((^|[\\/$%{:])(temp|tmp|tmpdir|scratchpad)([^a-z]|$)|[\\/]bin[\\/]|[\\/]obj[\\/]|^bin[\\/]|^obj[\\/]|[\\/]target[\\/])'
is_temp_path() {   # $1 = caminho em minúsculas; 0 = pasta temporária
  [[ "$1" =~ $TEMP_RE ]] || return 1
  [[ "$1" == *..* ]] || return 0
  norm_path "$1"; [[ "$REPLY/" =~ $TEMP_RE ]]
}

ASK_REASON=""
REPLY=""

deny() {
  echo "BLOQUEADO pela regra do projeto: $1" >&2
  echo "Se for algo que o Guilherme precisa fazer, prepare o comando exato e peça a ele. Não tente outro caminho." >&2
  exit 2
}
ask() { [[ -z "$ASK_REASON" ]] && ASK_REASON="$1"; return 0; }
# A pergunta que precisa ser lida primeiro (a leitura fiel parou ou não rodou): vai na frente do motivo já guardado,
# que fica depois de "Também:" (revisão do a501aef: com um "dotnet run" antes, o motivo escondia a parada)
ask_front() { ASK_REASON="$1${ASK_REASON:+ Também: $ASK_REASON}"; return 0; }

# ---------- leitura do JSON ----------
input="$(cat)"
re_cmd='"command"[[:space:]]*:[[:space:]]*"((\\.|[^"\\])*)"'
cmd=""
if [[ "$input" =~ $re_cmd ]]; then cmd="${BASH_REMATCH[1]}"; else exit 0; fi
cmd_json="$cmd"   # o texto como veio no JSON, sem nenhuma troca (GR-012: a forma exata do gh pr merge)
cmd="${cmd//\\\\/$'\x01'}"
cmd="${cmd//\\\"/\"}"
cmd="${cmd//\\n/$'\n'}"
cmd_tab="$cmd"   # antes da troca do tab: a passada dos heredocs dos furos 5 (FW_HDMODE=1) lê o tab como tab
cmd="${cmd//\\t/ }"
# A leitura do PowerShell (cmd_alt, conferida a mais; só nega): o CR termina o comando (echo a, CR e git push
# são dois comandos), e os espaços Unicode que o PowerShell aceita como separador (o NBSP, U+0085, U+1680,
# U+2000 a U+200A, U+2028, U+2029, U+202F, U+205F, U+3000, o \v e o \f; conferidos no analisador do
# PowerShell 5.1 em 2026-11-16) separam palavras: git, NBSP e push é o git push. As aspas tipográficas são
# aspas (g‘it’ é o git). Vale para as duas ferramentas: um powershell -c pela ferramenta Bash lê igual.
alt_read() {   # $1 = o texto, $2 = o que o \u0009 vira; REPLY = a leitura do PowerShell (já com a \ e a / decodificadas)
  local t="$1" p
  t="${t//\\r$'\n'/$'\n'}"; t="${t//\\r/$'\n'}"   # o CRLF é uma quebra só
  t="${t//\\u000[aAdD]/$'\n'}"
  t="${t//\\f/ }"
  t="${t//\\u0009/$2}"
  for p in '\\u000[bBcC]' '\\u0085' '\\u00[aA]0' '\\u1680' '\\u200[0-9aA]' '\\u202[89fF]' '\\u205[fF]' '\\u3000'; do
    t="${t//$p/ }"
  done
  for p in $'\v' $'\f' $'\xc2\x85' $'\xc2\xa0' $'\xe1\x9a\x80' $'\xe2\x80\xa8' $'\xe2\x80\xa9' $'\xe2\x80\xaf' $'\xe2\x81\x9f' $'\xe3\x80\x80' \
    $'\xe2\x80\x80' $'\xe2\x80\x81' $'\xe2\x80\x82' $'\xe2\x80\x83' $'\xe2\x80\x84' $'\xe2\x80\x85' $'\xe2\x80\x86' $'\xe2\x80\x87' \
    $'\xe2\x80\x88' $'\xe2\x80\x89' $'\xe2\x80\x8a'; do
    t="${t//"$p"/ }"
  done
  t="${t//\\u201[89aAbB]/\'}"; t="${t//\\u201[cCdDeE]/\"}"
  for p in $'\xe2\x80\x98' $'\xe2\x80\x99' $'\xe2\x80\x9a' $'\xe2\x80\x9b'; do t="${t//"$p"/\'}"; done
  for p in $'\xe2\x80\x9c' $'\xe2\x80\x9d' $'\xe2\x80\x9e'; do t="${t//"$p"/\"}"; done
  t="${t//\\\//\/}"
  REPLY="${t//$'\x01'/\\}"
  return 0
}
alt_read "$cmd" ' '; cmd_alt="$REPLY"
# a mesma leitura com o tab de verdade (cmd_fw; furos 5, item 3: o <<- só tira tabs, e com o tab trocado por espaço não
# dava para separar o fim que o bash aceita do que ele não aceita) é feita do cmd_tab no fim, só quando a passada dos
# heredocs roda
cmd="${cmd//\\r/}"
cmd="${cmd//\\\//\/}"
cmd="${cmd//$'\x01'/\\}"

# Ferramenta (vem no JSON). Só a do PowerShell tira a crase do nome do programa na segunda passada: lá ela
# é escape e some (g`it é o git); no bash é substituição de comando. Sem o campo, vale o lado fechado.
TOOL=""
re_tool='"tool_name"[[:space:]]*:[[:space:]]*"([^"\\]*)"'
if [[ "$input" =~ $re_tool ]]; then TOOL="${BASH_REMATCH[1]}"; fi
ALIAS_BT=1; [[ "$TOOL" == Bash ]] && ALIAS_BT=0
# O shell que lê o texto (só a passada fiel usa; ver "a leitura fiel das aspas"): bash pela ferramenta Bash, ps pela
# do PowerShell, cmd no cmd /c. O bash -c, o powershell -Command, o cmd /c, o iex e o texto do pipe trocam o valor no
# nível de dentro (analyze_in). Sem o campo da ferramenta, a passada fiel roda nas duas leituras.
SHELL_CTX=ps; [[ "$TOOL" == Bash ]] && SHELL_CTX=bash

# Diretório da sessão (vem no JSON). As consultas ao git olham para ele, não para onde o hook roda.
SESSION_CWD=""
re_cwd='"cwd"[[:space:]]*:[[:space:]]*"((\\.|[^"\\])*)"'
if [[ "$input" =~ $re_cwd ]]; then SESSION_CWD="${BASH_REMATCH[1]}"; SESSION_CWD="${SESSION_CWD//\\\\/\\}"; fi
G=(git); [[ -n "$SESSION_CWD" && -d "$SESSION_CWD" ]] && G=(git -C "$SESSION_CWD")

declare -A ENVV=()
# O que o "env" do comando atual tirou do ambiente (-i limpa tudo, -u X tira X) e o que ele
# definiu depois. Só serve para o ambiente de teste do app: as negações continuam olhando o ENVV todo.
SEG_CLEAR=0; SEG_UNSET=" "; SEG_SET=" "
env_get() {   # REPLY = valor da variável como o programa do comando atual a vê
  local n="$1"
  if [[ "$SEG_SET" == *" $n "* ]]; then REPLY="${ENVV[$n]-}"
  elif (( SEG_CLEAR )) || [[ "$SEG_UNSET" == *" $n "* ]]; then REPLY=""
  else REPLY="${ENVV[$n]-}"; fi
  return 0
}
# A visão do bash (só na ferramenta Bash): o ENVV guarda toda atribuição antes de um programa, em qualquer
# comando, e vale para o comando inteiro. No bash, X=v; cmd não chega ao cmd (é variável do shell, sem
# export). Só chega o que vem na mesma linha antes do programa (X=v cmd, SEG_PRE), o export (export X=v,
# declare -x, ou X=v; export X: EXPV) e o env (SEG_SET). O check_app_env e o check_sim_env conferem as duas
# visões e negam se qualquer uma nega; as outras regras continuam olhando o ENVV todo.
declare -A EXPV=() SHELLV=() SEG_PRE=()
env_get_bash() {   # REPLY = valor da variável como o programa do comando atual a vê no bash
  local n="$1"
  if [[ "$SEG_SET" == *" $n "* ]]; then REPLY="${ENVV[$n]-}"
  elif (( SEG_CLEAR )) || [[ "$SEG_UNSET" == *" $n "* ]]; then REPLY=""
  elif [[ -n "${SEG_PRE[$n]+x}" ]]; then REPLY="${SEG_PRE[$n]}"
  else REPLY="${EXPV[$n]-}"; fi
  return 0
}
# Na 1ª passada (ferramenta Bash): export X=v, declare/typeset -x X=v e o export X de uma variável do shell
# vão para o EXPV; X=v sozinho, local, declare sem -x e readonly ficam no SHELLV (não chegam ao programa).
# X=v cmd é o prefixo do comando, lido na 2ª passada (SEG_PRE).
bash_assign_scan() {   # $@ = os tokens de um comando
  local -a v=("$@"); local j=0 k=0 mode=shell t
  [[ "${v[0]-}" == "$PIPE_MARK" || "${v[0]-}" == "$FMARK" ]] && v=("${v[@]:1}")
  case "${v[0]-}" in
    export) mode=exp; j=1;;
    declare|typeset|local|readonly)
      j=1
      while (( j < ${#v[@]} )) && [[ "${v[j]}" == -* ]]; do
        if [[ "${v[0]}" != local && "${v[0]}" != readonly && "${v[j]}" == -*x* ]]; then mode=exp; fi
        (( j++ )) || true
      done;;
    *)
      while (( k < ${#v[@]} )) && [[ "${v[k]}" =~ ^[A-Za-z_][A-Za-z0-9_]*= ]]; do (( k++ )) || true; done
      (( k < ${#v[@]} )) && return 0   # X=v cmd: o prefixo, na 2ª passada
      ;;
  esac
  for (( ; j < ${#v[@]}; j++ )); do
    t="${v[j]}"
    if [[ "$t" =~ ^([A-Za-z_][A-Za-z0-9_]*)=(.*)$ ]]; then
      local n="${BASH_REMATCH[1]}"; expand_inline "${BASH_REMATCH[2]}"
      if [[ "$mode" == exp ]]; then EXPV[$n]="$REPLY"; else SHELLV[$n]="$REPLY"; fi
    elif [[ "$mode" == exp && "$t" =~ ^[A-Za-z_][A-Za-z0-9_]*$ && -n "${SHELLV[$t]+x}" ]]; then
      EXPV[$t]="${SHELLV[$t]}"
    fi
  done
  return 0
}
# NOME=$(…) sem aspas no prefixo de um comando, seguido de espaço ou do fim: o corte no "(" separava a
# variável do resto do comando (PITWALL_DATA_DIR=$(mktemp -d) … dotnet run virava "PITWALL_DATA_DIR=$",
# "mktemp -d" e o resto), e a visão do bash não via a variável no prefixo do app. Aqui o $(…) vira __SUBST__
# no lugar, e o que estava dentro fica numa linha logo antes do comando, onde o corte o deixava: é conferido
# como comando e o estado dele (o cd, o git switch) vale como na main. A marca do pipe que estava no começo da
# linha passa para ele, como na main. Só no prefixo (antes, só atribuições, ou um export): em
# echo X=$(a) git push o git push é argumento do echo para o bash, mas a main o confere como comando, e assim
# continua. Colado em outra coisa (X=$(a)git push) também fica como está. Na visão de sempre o valor
# continua não vazio e sem sentido, como o "$" que o corte deixava.
# Revisão do 7489d5a: o valor das atribuições antes do NOME não pode ter ( ) { } < > & | nem crase. O corte
# seguinte (ou o split_redirect) parte a atribuição no meio do valor, e o comando juntado ao prefixo virava
# argumento de um programa falso (Y=$(true)x X=$(true) git push, Y=x}b …, Y=a>b …); a main conferia o
# git push como comando. E o de dentro não pode ter "=": uma atribuição ali, posta antes do prefixo, mudava a
# ordem do ENVV (PITWALL_SDK_SUFFIX=-sim X=$(PITWALL_SDK_SUFFIX=x) SdkSimulator.exe: a main lê o x por último).
RE_PREFIX_ONLY='^[[:space:]]*(export[[:space:]]+)?([A-Za-z_][A-Za-z0-9_]*=[^[:space:](){}<>&|`]*[[:space:]]+)*$'
cut_assign_subst() {   # $1 = o texto sem aspas; REPLY = o texto trocado
  local t="$1" out="" pre m rest after c depth i cur head line mk
  while [[ "$t" =~ (^|[[:space:]])[A-Za-z_][A-Za-z0-9_]*=\$\( ]]; do
    m="${BASH_REMATCH[0]}"
    pre="${t%%"$m"*}"; rest="${t:${#pre}+${#m}}"
    depth=1; i=0
    while (( i < ${#rest} && depth > 0 )); do
      c="${rest:i:1}"
      if [[ "$c" == "(" ]]; then depth=$((depth+1)); elif [[ "$c" == ")" ]]; then depth=$((depth-1)); fi
      i=$((i+1))
    done
    cur="$out$pre${m%%[A-Za-z_]*}"            # até o começo do NOME
    if [[ "$cur" == *$'\n'* ]]; then head="${cur%$'\n'*}"$'\n'; line="${cur##*$'\n'}"; else head=""; line="$cur"; fi
    mk=""; if [[ "$line" == "$PIPE_MARK"* ]]; then mk="$PIPE_MARK"; line="${line#"$PIPE_MARK"}"; fi
    if (( depth == 0 )); then
      after="${rest:i}"
      if [[ ( -z "$after" || "${after:0:1}" == [[:space:]] ) && "$line" =~ $RE_PREFIX_ONLY && "${rest:0:i-1}" != *=* ]]; then
        out="$head$mk ${rest:0:i-1}"$'\n'"$line${m#"${m%%[A-Za-z_]*}"}"; out="${out%\$\(}__SUBST__"
        t="$after"; continue
      fi
    fi
    out+="$pre$m"; t="$rest"
  done
  REPLY="$out$t"
  return 0
}

# ---------- a passada fiel (F): a palavra de atribuição como o bash a lê (só nega) ----------
# O split_redirect e o corte em ( ) { } partiam a atribuição no meio do valor, e o comando virava argumento de
# um programa falso: Y=a>b git push (o "Y=a" virava o programa), Y=x}b git push, Y=$(true)x git push,
# A=$(true) B=$(true)x git push, env Y=x}b git push. Para o bash, a palavra NOME=valor só termina num espaço, num
# < ou > (o redirecionamento) ou num &; o { e o } colados são texto, e o $(…) é uma substituição. Na passada F a
# palavra é reescrita assim: o { e o } ficam protegidos do corte, o < e o > ganham um espaço antes, e cada $(…)
# vira __SUBST__ no lugar, com o texto de dentro (reescrito do mesmo jeito) numa linha logo antes do comando. O
# $(…) sozinho no lugar do programa ($(true) bash) sai, e o comando seguinte é o programa. O {owner}/{repo} do
# gh api também fica protegido do corte. Num comando que recebe um pipe, todas essas linhas leem o pipe: a
# primeira leva a marca do pipe (PIPE_MARK) e as outras a FMARK, que usa o mesmo lado esquerdo (echo git push |
# X=$(true) bash: na main, a marca ia para o true, e o bash ficava sem conferência). A passada F roda depois da
# da main, com o estado zerado, e o veredito é o mais fechado das duas: ela nunca solta o que a main nega.
FAITHFUL=0
FMARK=$'\x03'; BR_OPEN=$'\x04'; BR_CLOSE=$'\x05'
# Furos 5: as marcas do bloco da variante (VSTART e VEND, item 5), as passadas a mais de um comando (RW_MODE: as
# palavras reservadas, item 1; ENV_PRECISE: a leitura certa do env, item 6), a passada dos heredocs (FW_HDMODE, itens
# 3 e 4; FW_HD2 = ela precisa rodar), as pastas dos cd do comando (CD_DIRS, item 2; GIT_BASE = a pasta de onde o git
# confere) e o orçamento de palavras das variantes (FW_VAR_WORDS)
VSTART=$'\x06'; VEND=$'\x07'
RW_MODE=0; ENV_PRECISE=0; FW_HDMODE=0; FW_HD2=0; CD_DIRS=(); GIT_BASE=(); FW_VAR_WORDS=0
RE_FW_ASSIGN='^[A-Za-z_][A-Za-z0-9_]*='
RE_GH_PLACEHOLDER='\{([a-z]+)\}'
find_close() {   # $1 = texto, $2 = posição logo depois do "$("; REPLY = posição do ")" que fecha, ou -1
  local t="$1" i="$2" n=${#1} d=1 c cs=0 p j usecase=0
  # case … esac no começo de um comando (furo 5, só no bash): o ")" dos padrões não fecha o $(; ali os parênteses
  # não contam. Sem achar o fecho assim, vale a contagem simples (a de antes).
  if [[ "${3-}" != simples && "$SHELL_CTX" == bash && "$t" == *case* ]] && (( FAITHFUL )); then usecase=1; fi
  while (( i < n )); do
    c="${t:i:1}"
    if (( usecase )) && [[ "$c" == c || "$c" == e ]]; then
      # o começo do comando: antes, só espaço até o "(" do $(, uma quebra de linha (o ; e o | já viraram linha) ou o &
      j=$((i-1)); while (( j >= 0 )) && [[ "${t:j:1}" == [' '$'\t'] ]]; do j=$((j-1)); done
      p="${t:j:1}"; (( j < 0 )) && p=$'\n'
      if [[ "$p" == '(' || "$p" == $'\n' || "$p" == '&' || "$p" == "$PIPE_MARK" ]]; then
        if [[ "${t:i:5}" == case[[:space:]] ]]; then cs=$((cs+1)); i=$((i+4)); continue; fi
        if (( cs > 0 )) && [[ "${t:i:4}" == esac ]]; then
          case "${t:i+4:1}" in ''|[[:space:]]|')') cs=$((cs-1)); i=$((i+4)); continue;; esac
        fi
      fi
    fi
    if (( cs == 0 )); then
      if [[ "$c" == "(" ]]; then d=$((d+1))
      elif [[ "$c" == ")" ]]; then d=$((d-1)); if (( d == 0 )); then REPLY=$i; return 0; fi; fi
    fi
    i=$((i+1))
  done
  if (( usecase )); then find_close "$1" "$2" simples; return 0; fi
  REPLY=-1
  return 0
}
fw_flush() {   # fecha a linha do faithful_rewrite (variáveis locais de quem chama)
  if [[ -n "$mark" ]]; then
    # Um pipe dentro do $(…) de um comando que já recebe um pipe: o lado esquerdo de cada um não dá para separar
    if [[ "$pre" == *"$PIPE_MARK"* || "$pre" == *"$FMARK"* ]]; then
      ask "Pipe para um comando com \$(…) que também tem pipe: o hook não sabe qual texto chega a cada programa; confira o que vai rodar."
    fi
    local l first=1
    while IFS= read -r l; do
      if (( first )); then out+="$PIPE_MARK $l"$'\n'; first=0; else out+="$FMARK $l"$'\n'; fi
    done <<<"$pre$line"
  else
    out+="$pre$line"$'\n'
  fi
  line=""; pre=""; mark=""; cmdpos=1; inword=0; assign=0
  return 0
}
FW_LEVEL=0
faithful_rewrite() {   # $1 = o texto (já com ; && || | trocados por linhas); REPLY = o texto reescrito
  local s="$1" n=${#1} i=0 c out="" line="" pre="" mark="" cmdpos=1 inword=0 assign=0 e rest
  # Sem = (atribuição) e sem $ ($(…), ${…}), a reescrita não muda nada: o texto sai como entrou, sem o laço por
  # caractere (um comando de 51 KB cheio de { levava 13 s nele; revisão do a501aef)
  # (com a quebra de linha no fim, como o fw_flush deixa a última linha: quem chama emenda o resto depois dela)
  if [[ "$s" != *'='* && "$s" != *'$'* ]]; then REPLY="$s"$'\n'; return 0; fi
  # $(…) dentro de $(…): a recursão tem limite, como o analyze (estourar a pilha sairia sem passar pelo trap)
  FW_LEVEL=$((FW_LEVEL+1)); (( FW_LEVEL > 8 )) && deny "comando aninhado demais para conferir"
  while (( i < n )); do
    c="${s:i:1}"
    if [[ "$c" == $'\n' ]]; then fw_flush; i=$((i+1)); continue; fi
    if [[ -z "$line" && -z "$pre" && -z "$mark" && "$c" == "$PIPE_MARK" ]]; then mark="$PIPE_MARK"; i=$((i+1)); continue; fi
    if [[ "$c" == [[:space:]] ]]; then line+="$c"; inword=0; assign=0; i=$((i+1)); continue; fi
    if (( ! inword )); then
      # uma janela do começo da palavra basta para o NOME= e o $( ; copiar o resto do texto a cada palavra deixava um
      # comando de 51 KB cheio de { em 13 s (revisão do a501aef). Um nome maior que a janela usa o texto todo.
      rest="${s:i:256}"
      if [[ "$rest" =~ ^[A-Za-z_][A-Za-z0-9_]{255}$ ]]; then rest="${s:i}"; fi
      if [[ "$rest" =~ $RE_FW_ASSIGN ]]; then
        line+="${BASH_REMATCH[0]}"; i=$((i+${#BASH_REMATCH[0]})); inword=1; assign=1; continue
      fi
      if (( cmdpos )) && [[ "${rest:0:2}" == '$(' ]]; then
        find_close "$s" $((i+2)); e=$REPLY
        if (( e > 0 )) && { (( e+1 >= n )) || [[ "${s:e+1:1}" == [[:space:]] ]]; }; then
          faithful_rewrite "${s:i+2:e-i-2}"; pre+="$REPLY"; i=$((e+1)); continue
        fi
      fi
      inword=1; assign=0; cmdpos=0
    fi
    # ${…} no bash (furo 5): no valor de uma atribuição, a palavra vai até o } que fecha, com espaço e tudo
    # (Y=${X:-a b}c git push … é uma atribuição só, e o git push é o programa); fora dela, ${NOME:-palavra} (e :=,
    # :+, sem os dois-pontos) vira a palavra, que o bash separa (git push origin ${X:-+main x} é git push origin
    # +main x). O $(…) de dentro também é conferido.
    if [[ "$c" == '$' && "${s:i+1:1}" == '{' && "$SHELL_CTX" == bash ]]; then
      fw_brace_close "$s" $((i+2)); e=$REPLY
      if (( e > 0 )); then
        local inner="${s:i+2:e-i-2}" prot
        if [[ "$inner" == *'$('* ]]; then faithful_rewrite "$inner"; pre+="$REPLY"; fi
        if (( assign )); then
          prot="${inner//[[:space:]]/_}"; prot="${prot//\{/$BR_OPEN}"; prot="${prot//\}/$BR_CLOSE}"; prot="${prot//[<>&()|]/_}"
          line+="\$$BR_OPEN$prot$BR_CLOSE"; i=$((e+1)); continue
        fi
        if [[ "$inner" =~ ^[A-Za-z_][A-Za-z0-9_]*:?[-=+](.*)$ ]]; then
          s="${s:0:i}${BASH_REMATCH[1]}${s:e+1}"; n=${#s}; continue
        fi
      fi
    fi
    if (( assign )); then
      case "$c" in
        '$')
          if [[ "${s:i+1:1}" == "(" ]]; then
            find_close "$s" $((i+2)); e=$REPLY
            if (( e > 0 )); then faithful_rewrite "${s:i+2:e-i-2}"; pre+="$REPLY"; line+="__SUBST__"; i=$((e+1)); continue; fi
          fi
          line+="$c";;
        '{') line+="$BR_OPEN";;
        '}') line+="$BR_CLOSE";;
        '\')
          # o escape do bash fica na palavra (Y=a\ b}c é uma palavra só); o espaço escapado vira _ para o corte
          # em palavras não separar a atribuição
          if (( i+1 < n )); then
            case "${s:i+1:1}" in
              '{') line+="\\$BR_OPEN";;
              '}') line+="\\$BR_CLOSE";;
              [[:space:]]|'('|')'|'<'|'>'|'&') line+='\_';;
              *) line+="$c${s:i+1:1}";;
            esac
            i=$((i+2)); continue
          fi
          line+="$c";;
        '<'|'>')
          # o redirecionamento termina a palavra; o alvo colado vem junto, e o programa ainda está por vir
          line+=" $c"; i=$((i+1))
          while (( i < n )) && [[ "${s:i:1}" != [[:space:]] ]]; do line+="${s:i:1}"; i=$((i+1)); done
          inword=0; assign=0; continue;;
        '&') line+="$c"; inword=0; assign=0; cmdpos=1;;
        *) line+="$c";;
      esac
      i=$((i+1)); continue
    fi
    case "$c" in
      '('|')'|'&'|'{'|'}') line+="$c"; inword=0; cmdpos=1;;
      *) line+="$c";;
    esac
    i=$((i+1))
  done
  fw_flush
  FW_LEVEL=$((FW_LEVEL-1))
  REPLY="$out"
  return 0
}
protect_placeholders() {   # $1 = texto; REPLY = o texto com o {owner}/{repo} (e qualquer {minúsculas}) protegido do corte
  local t="$1" o="" m
  while [[ "$t" =~ $RE_GH_PLACEHOLDER ]]; do
    m="${BASH_REMATCH[0]}"; o+="${t%%"$m"*}$BR_OPEN${BASH_REMATCH[1]}$BR_CLOSE"; t="${t#*"$m"}"
  done
  REPLY="$o$t"
  return 0
}

# ---------- a variante com a expansão inteira (só na passada fiel; furos 5, item 5) ----------
# O corte no { , no } e no ( parte o ${…} e o $(…): git push origin ${X}+main vira "git push origin $", "X" e "+main",
# e o +main (que o bash empurra forçado com o X vazio) nunca chega ao git como refspec; ${X}{a,+main}, {a${x#\}},+main}
# e $(true)+main também. A leitura de sempre fica como está (os comandos que o corte mostra continuam conferidos), e a
# linha ganha, logo antes dela, uma variante com cada ${…} protegido do corte e cada $(…) trocado por $__SUBST__ (o de
# dentro já é conferido pela leitura de sempre). A variante vai entre as linhas VSTART e VEND: ela não entra nas
# atribuições, e o estado que ela mexe volta ao que era no fim (só nega ou pergunta a mais). O refspec que começa por
# uma expansão e tem + depois dela é forçado (lead_exp_plus, no check_git).
fw_exp_close() {   # $1 = texto, $2 = posição logo depois do "${"; REPLY = posição do } que fecha, ou -1
  local t="$1" i="$2" n=${#1} d=1 c
  while (( i < n )); do
    c="${t:i:1}"
    if [[ "$SHELL_CTX" == ps ]]; then
      if [[ "$c" == '`' ]]; then i=$((i+2)); continue; fi
      if [[ "$c" == '}' ]]; then REPLY=$i; return 0; fi
    else
      if [[ "$c" == '\' ]]; then i=$((i+2)); continue; fi
      if [[ "$c" == '{' ]]; then d=$((d+1)); elif [[ "$c" == '}' ]]; then d=$((d-1)); if (( d == 0 )); then REPLY=$i; return 0; fi; fi
    fi
    i=$((i+1))
  done
  REPLY=-1
  return 0
}
fw_protect_exp() {   # $1 = uma linha; REPLY = a linha com cada ${…} protegido do corte e cada $(…) trocado por $__SUBST__
  local t="$1" out="" pre e inner esc='\'
  [[ "$SHELL_CTX" == ps ]] && esc='`'
  while [[ -n "$t" ]]; do
    pre="${t%%["$esc"\$]*}"; out+="$pre"; t="${t:${#pre}}"
    [[ -z "$t" ]] && break
    if [[ "${t:0:1}" == "$esc" ]]; then out+="${t:0:2}"; t="${t:2}"; continue; fi
    if [[ "${t:1:1}" == '{' ]]; then
      fw_exp_close "$t" 2; e=$REPLY
      if (( e > 0 )); then
        inner="${t:2:e-2}"; inner="${inner//\{/$BR_OPEN}"; inner="${inner//\}/$BR_CLOSE}"; inner="${inner//[[:space:]()<>&|;]/_}"
        out+="\$$BR_OPEN$inner$BR_CLOSE"; t="${t:e+1}"; continue
      fi
    elif [[ "${t:1:1}" == '(' && "${t:2:1}" != '(' ]]; then
      find_close "$t" 2; e=$REPLY
      if (( e > 0 )); then out+='$__SUBST__'; t="${t:e+1}"; continue; fi
    fi
    out+='$'; t="${t:1}"
  done
  REPLY="$out"
  return 0
}
fw_variants() {   # $1 = o texto (uma linha por comando); REPLY = o texto com a variante antes de cada linha com ${ ou $(
  local ln v out=""
  if [[ "$1" != *'${'* && "$1" != *'$('* ]]; then REPLY="$1"; return 0; fi
  while IFS= read -r ln; do
    if [[ "$ln" == *'${'* || "$ln" == *'$('* ]]; then
      fw_protect_exp "$ln"; v="$REPLY"
      if [[ "$v" != "$ln" ]]; then
        # sem a marca do pipe: a variante não recebe o lado esquerdo (a linha de sempre recebe)
        v="${v#"$PIPE_MARK"}"; v="${v#"$FMARK"}"
        out+="$VSTART"$'\n'"$v"$'\n'"$VEND"$'\n'
      fi
    fi
    out+="$ln"$'\n'
  done <<<"$1"
  REPLY="$out"
  return 0
}
# O refspec que começa por uma ou mais expansões ($x, ${…}, $1, $@, o $env:X do PowerShell, o $__SUBST__ da variante)
# seguidas de +: com elas vazias, é um push forçado (git push origin $x+main)
RE_LEAD_VAR='^\$([A-Za-z_][A-Za-z0-9_]*(:[A-Za-z_][A-Za-z0-9_]*)?|[0-9@*#?!$-])'
lead_exp_plus() {   # $1 = refspec; 0 = começa por expansões e tem + logo depois delas
  local r="$1" n=0 d j c
  while [[ "$r" == '$'* ]]; do
    if [[ "${r:1:1}" == '{' ]]; then
      d=0; j=1
      while (( j < ${#r} )); do
        c="${r:j:1}"
        if [[ "$c" == '\' || "$c" == '`' ]]; then j=$((j+2)); continue; fi
        if [[ "$c" == '{' ]]; then d=$((d+1)); elif [[ "$c" == '}' ]]; then d=$((d-1)); (( d == 0 )) && break; fi
        j=$((j+1))
      done
      (( j >= ${#r} )) && return 1
      r="${r:j+1}"
    elif [[ "$r" =~ $RE_LEAD_VAR ]]; then r="${r:${#BASH_REMATCH[0]}}"
    else return 1; fi
    n=$((n+1))
  done
  (( n > 0 )) && [[ "$r" == +* ]]
}

# ---------- a leitura fiel das aspas, dos comentários e das linhas continuadas (só na passada F) ----------
# A leitura da main é uma só para as duas ferramentas: \" e `" escapam a aspa dupla, '' é a aspa simples escapada,
# não há comentário, e a \ e a crase no fim da linha juntam as linhas nas duas. Quando ela erra onde uma aspa fecha, o
# resto do comando fica "entre aspas" e não é conferido (furos 4): echo "a\\" (no bash, a aspa fecha), echo $'x\' ',
# # it's, echo \' e, no PowerShell, echo "a\", echo `' e # it's. O bash roda as linhas de antes mesmo com uma aspa
# sem fechar no fim (conferido em 2026-11-17), então a aspa que sobra não protege nada.
# Na passada fiel, as aspas são lidas como o shell do nível as lê (SHELL_CTX; conferido no bash 5.3 e no analisador do
# PowerShell 5.1 em 2026-11-17):
#  - bash: '…' sem escape ('ma''in' é main); $'…' com \ (decodificado: $'\x2bmain' é +main); "…" com \ , e o $(…) e a
#    crase de dentro viram SUBS, lidos com as aspas próprias; $"…" é "…"; fora das aspas, a \ escapa o caractere
#    seguinte e, antes da quebra de linha, junta as linhas (a crase não); # no começo de palavra é comentário até o fim
#    da linha; a crase fora das aspas é substituição de comando e vira $(…) (o furo 2, também no valor de uma
#    atribuição e no pipe); ${NOME:-palavra} (e :=, :+) dentro das aspas duplas vira a palavra;
#  - PowerShell: '…' com '' ; "…" com a crase e o "" ; fora das aspas, a crase escapa o caractere seguinte e, antes da
#    quebra de linha, junta as linhas (a \ não); # e <# … #> no começo de palavra são comentário.
# O cmd fica com a leitura da main.
analyze_in() {   # $1 = o shell do nível de dentro (bash|ps|cmd), $2.. = como o analyze
  local SHELL_CTX="$1"; shift
  # na passada fiel antiga (FW_LEGACY), todos os níveis ficam com a leitura dela
  if (( FW_LEGACY )); then SHELL_CTX=cmd; fi
  analyze "$@"
}
FW_LEGACY=0; FW_STOP=0
# Os conjuntos de caracteres que param cada leitura (entre aspas simples, a \ dobrada é a \ do padrão)
FWP_TOP_BASH='['\''"\\#$`]'; FWP_TOP_PS='['\''"`#<]'
FWP_DQ_BASH='["\\$`]';       FWP_DQ_PS='["$`]'
FWP_SUB_BASH='[()'\''"\\`]'; FWP_SUB_PS='[()'\''"`]'
FWP_BT='[`\\]';              FWP_ANSI='['\''\\]'
# Onde um # começa comentário: depois de espaço, quebra de linha, ; & ou |. Depois de ( ) { } < > não (no bash, o
# ) de $(true)#x é parte da palavra; na revisão do a88760e, Y=$(true)#x git push … passava). Ler menos comentário só
# faz a leitura conferir mais.
FW_WS_BASH=$' \t\n;&|';      FW_WS_PS=$' \t\n;&|'
FW_NEST=0; FW_C=""; FW_CLOSED=0
fw_nest() { FW_NEST=$((FW_NEST+1)); if (( FW_NEST > 60 )); then deny "comando aninhado demais para conferir"; fi; return 0; }
fw_word_start() {   # $1 = o texto já lido; 0 = o próximo caractere começa uma palavra
  [[ -z "$1" ]] && return 0
  local l="${1: -1}"
  if [[ "$SHELL_CTX" == ps ]]; then [[ "$FW_WS_PS" == *"$l"* ]]; else [[ "$FW_WS_BASH" == *"$l"* ]]; fi
}
fw_sq() {   # $1 = o texto logo depois da aspa simples; REPLY = quanto foi lido (com a aspa que fecha); FW_C = o conteúdo
  local r="$1" c="" seg total=0
  while :; do
    seg="${r%%\'*}"
    if [[ "$seg" == "$r" ]]; then c+="$r"; total=$((total+${#r})); break; fi   # sem fechar: até o fim
    c+="$seg"; r="${r:${#seg}+1}"; total=$((total+${#seg}+1))
    # no PowerShell, '' dentro das aspas simples é uma aspa; no bash, fecha e abre de novo (o texto é o mesmo)
    if [[ "${r:0:1}" == "'" ]]; then
      if [[ "$SHELL_CTX" == ps ]]; then c+="'"; fi
      r="${r:1}"; total=$((total+1)); continue
    fi
    break
  done
  FW_C="$c"; REPLY=$total
  return 0
}
fw_ansi() {   # $1 = o texto logo depois de $' (bash); REPLY = quanto foi lido; FW_C = o conteúdo decodificado
  local r="$1" raw="" seg two total=0 d
  while :; do
    seg="${r%%$FWP_ANSI*}"
    raw+="$seg"; r="${r:${#seg}}"; total=$((total+${#seg}))
    [[ -z "$r" ]] && break
    if [[ "${r:0:1}" == "'" ]]; then total=$((total+1)); break; fi
    two="${r:0:2}"; raw+="$two"; r="${r:${#two}}"; total=$((total+${#two}))
  done
  d="${raw//\\\'/\'}"; d="${d//\\\"/\"}"; d="${d//\\\?/?}"; d="${d//\\c/?}"
  printf -v FW_C '%b' "$d" 2>/dev/null || FW_C="$raw"
  REPLY=$total
  return 0
}
fw_bt() {   # $1 = o texto logo depois da crase (bash); REPLY = quanto foi lido (com a crase que fecha); FW_C = o de dentro
  local r="$1" c="" seg total=0 nx
  while :; do
    seg="${r%%$FWP_BT*}"
    c+="$seg"; r="${r:${#seg}}"; total=$((total+${#seg}))
    [[ -z "$r" ]] && break
    if [[ "${r:0:1}" == '`' ]]; then total=$((total+1)); break; fi
    nx="${r:1:1}"
    case "$nx" in '$'|'`'|'\') c+="$nx";; *) c+="\\$nx";; esac
    r="${r:2}"; total=$((total+2))
  done
  FW_C="$c"; REPLY=$total
  return 0
}
RE_PARAM_DEFAULT='\$\{[A-Za-z_][A-Za-z0-9_]*:?[-=+]([^{}]*)\}'
fw_param_defaults() {   # $1 = texto; REPLY = o texto com cada ${NOME:-palavra} (e :=, :+, sem os dois-pontos) trocado pela palavra
  local t="$1" m k=0
  while [[ "$t" =~ $RE_PARAM_DEFAULT ]] && (( k < 50 )); do
    m="${BASH_REMATCH[0]}"; t="${t%%"$m"*}${BASH_REMATCH[1]}${t#*"$m"}"; k=$((k+1))
  done
  REPLY="$t"
  return 0
}
fw_dq() {   # $1 = o texto logo depois da aspa dupla; REPLY = quanto foi lido (com a aspa que fecha); FW_C = o conteúdo
  local r="$1" c="" pre total=0 nx k inner
  fw_nest
  while :; do
    if [[ "$SHELL_CTX" == ps ]]; then pre="${r%%$FWP_DQ_PS*}"; else pre="${r%%$FWP_DQ_BASH*}"; fi
    c+="$pre"; r="${r:${#pre}}"; total=$((total+${#pre}))
    [[ -z "$r" ]] && break                                         # sem fechar: até o fim
    case "${r:0:1}" in
      '"')
        if [[ "$SHELL_CTX" == ps && "${r:1:1}" == '"' ]]; then c+='"'; r="${r:2}"; total=$((total+2)); continue; fi
        total=$((total+1)); break;;
      '\')                                                          # bash
        nx="${r:1:1}"
        case "$nx" in $'\n') ;; '$'|'`'|'"'|'\') c+="$nx";; *) c+="\\$nx";; esac
        r="${r:2}"; total=$((total+2));;
      '`')
        if [[ "$SHELL_CTX" == ps ]]; then c+="${r:1:1}"; r="${r:2}"; total=$((total+2)); continue; fi
        fw_bt "${r:1}"; k=$REPLY; SUBS+=("$FW_C"); c+="\`$FW_C\`"; r="${r:k+1}"; total=$((total+k+1));;
      '$')
        if [[ "${r:1:1}" == '(' ]]; then
          fw_subst "${r:2}"; k=$REPLY
          if (( FW_CLOSED )); then inner="${r:2:k-1}"; else inner="${r:2}"; fi
          SUBS+=("$inner"); c+="\$($inner)"; r="${r:k+2}"; total=$((total+k+2))
        else c+='$'; r="${r:1}"; total=$((total+1)); fi;;
    esac
  done
  FW_NEST=$((FW_NEST-1))
  if [[ "$SHELL_CTX" == bash ]]; then fw_param_defaults "$c"; c="$REPLY"; fi
  FW_C="$c"; REPLY=$total
  return 0
}
fw_subst() {   # $1 = o texto logo depois de "$("; REPLY = quanto foi lido até o ")" que fecha (com ele); FW_CLOSED
  local r="$1" d=1 pre total=0 k closed=0
  fw_nest
  while :; do
    if [[ "$SHELL_CTX" == ps ]]; then pre="${r%%$FWP_SUB_PS*}"; else pre="${r%%$FWP_SUB_BASH*}"; fi
    r="${r:${#pre}}"; total=$((total+${#pre}))
    [[ -z "$r" ]] && break
    case "${r:0:1}" in
      '(') d=$((d+1)); r="${r:1}"; total=$((total+1));;
      ')') d=$((d-1)); r="${r:1}"; total=$((total+1)); if (( d == 0 )); then closed=1; break; fi;;
      "'") fw_sq "${r:1}"; k=$REPLY; r="${r:k+1}"; total=$((total+k+1));;
      '"') fw_dq "${r:1}"; k=$REPLY; r="${r:k+1}"; total=$((total+k+1));;
      '\') r="${r:2}"; total=$((total+2));;                         # bash
      '`')
        if [[ "$SHELL_CTX" == ps ]]; then r="${r:2}"; total=$((total+2))
        else fw_bt "${r:1}"; k=$REPLY; r="${r:k+1}"; total=$((total+k+1)); fi;;
    esac
  done
  FW_NEST=$((FW_NEST-1))
  FW_CLOSED=$closed; REPLY=$total
  return 0
}
fw_strip_quotes() {   # como o strip_quotes, com as aspas do shell do nível (SHELL_CTX bash ou ps); STRIPPED, QS, QT, SUBS
  local rest="$1" out="" pre c nx k inner
  fw_nest
  while [[ -n "$rest" ]]; do
    if [[ "$SHELL_CTX" == ps ]]; then pre="${rest%%$FWP_TOP_PS*}"; else pre="${rest%%$FWP_TOP_BASH*}"; fi
    out+="$pre"; rest="${rest:${#pre}}"
    [[ -z "$rest" ]] && break
    c="${rest:0:1}"; nx="${rest:1:1}"
    case "$c" in
      '\')                                                          # bash
        # a \ fica no texto (as regras de depois a conferem como na main); a do nome do programa sai no prog_name
        if [[ "$nx" == $'\n' ]]; then rest="${rest:2}"; else out+="${rest:0:2}"; rest="${rest:2}"; fi;;
      '`')
        if [[ "$SHELL_CTX" == ps ]]; then
          if [[ "$nx" == $'\n' ]]; then rest="${rest:2}"; else out+="${rest:0:2}"; rest="${rest:2}"; fi
        else
          # bash: substituição de comando; o de dentro é lido com as aspas próprias e vira $(…)
          fw_bt "${rest:1}"; k=$REPLY; inner="$FW_C"; rest="${rest:k+1}"
          fw_strip_quotes "$inner"; out+="\$($STRIPPED)"
        fi;;
      '$')                                                          # bash
        if [[ "$nx" == '$' ]]; then out+='$$'; rest="${rest:2}"      # $$ é o PID: o ' seguinte é uma aspa comum
        elif [[ "$nx" == "'" ]]; then
          fw_ansi "${rest:2}"; k=$REPLY; QS+=("$FW_C"); QT+=("'"); out+="QSTR$(( ${#QS[@]} - 1 ))"; rest="${rest:k+2}"
        elif [[ "$nx" == '"' ]]; then rest="${rest:1}"
        else out+='$'; rest="${rest:1}"; fi;;
      '#'|'<')
        if [[ "$c" == '<' && "$nx" != '#' ]] || ! fw_word_start "$out"; then out+="$c"; rest="${rest:1}"; continue; fi
        if [[ "$c" == '#' ]]; then pre="${rest%%$'\n'*}"; rest="${rest:${#pre}}"   # comentário até o fim da linha
        else pre="${rest#*'#>'}"; if [[ "$pre" == "$rest" ]]; then rest=""; else rest="$pre"; fi; out+=' '; fi;;
      "'")
        fw_sq "${rest:1}"; k=$REPLY; QS+=("$FW_C"); QT+=("'"); out+="QSTR$(( ${#QS[@]} - 1 ))"; rest="${rest:k+1}";;
      '"')
        fw_dq "${rest:1}"; k=$REPLY; QS+=("$FW_C"); QT+=('"'); out+="QSTR$(( ${#QS[@]} - 1 ))"; rest="${rest:k+1}";;
    esac
  done
  FW_NEST=$((FW_NEST-1))
  STRIPPED="$out"
  return 0
}

# Os heredocs como o shell do nível os lê (só na passada F; furo 3). A main para de ler o resto do comando quando
# erra o marcador: cat <<<x (o here-string do bash não é heredoc), <<X-Y, <<X.Y, <<X# e <<X'' (a palavra vai até um
# espaço ou um ; & | ( ) < >, e as aspas saem dela), o <<y dentro de aspas, de comentário ou de $((1<<y)), e o fim
# com espaços em volta (o bash só fecha com a linha igual ao marcador, ou com os tabs no começo tirados no <<-). No
# PowerShell, o here-string só fecha com '@ (ou "@, o mesmo tipo de aspa) no começo da linha: ' '@' com espaço antes é
# corpo. No bash, @' não é here-string (são aspas simples comuns). O <<< vira HERESTRING: um interpretador no mesmo
# comando é negado, como com o heredoc.
ps_herestring_strip() {   # $1 = texto; REPLY = o texto sem o corpo dos here-strings do PowerShell, como a main os tira
  REPLY="$(printf '%s\n' "$1" | awk '
    BEGIN { ps=0 }
    {
      if (ps) { if ($0 ~ /^[ \t]*["\x27]@/) { ps=0; sub(/^[ \t]*["\x27]@/, ""); print } next }
      line=$0
      if (line ~ /@["\x27][ \t]*$/) { ps=1; sub(/@["\x27][ \t]*$/, " HERESTRING", line) }
      print line
    }')"
  return 0
}
fw_strip_heredocs() {   # $1 = texto; REPLY = o texto sem o corpo dos heredocs
  if [[ "$SHELL_CTX" == ps ]]; then
    if [[ "$1" != *"<<"* && "$1" != *'@"'* && "$1" != *"@'"* ]]; then REPLY="$1"; return 0; fi
    # As aspas, os comentários e o $(…) são acompanhados de uma linha para a outra: o @' que fecha uma string
    # (Write-Output '@'), ou que está num comentário, não abre here-string. O << é erro de análise no PowerShell
    # (nada roda); fica como na main.
    REPLY="$(printf '%s\n' "$1" | awk '
      function push(x) { st[++sp]=x; pd[sp]=0 }
      function pop() { if (sp>0) sp-- }
      function top() { return (sp>0) ? st[sp] : "N" }
      function wst(o,   l) { if (o=="") return 1; l=substr(o, length(o), 1); return index(" \t;&|", l) > 0 }
      BEGIN { sp=0; hq=""; skip=0; term=""; expand=0 }
      {
        line=$0
        if (skip) {
          t=line; gsub(/^[ \t]+|[ \t]+$/, "", t); if (t==term) { skip=0; next }
          if (expand && (index(line, "$(") || index(line, "`"))) print " HEREDOC_SUBST "
          next
        }
        if (top()=="H") {
          if (substr(line, 1, 2) != hq "@") { if (hq=="\"" && index(line, "$(")) print " HEREDOC_SUBST "; next }
          pop(); line=substr(line, 3)
        }
        out=""; i=1; n=length(line)
        while (i<=n) {
          c=substr(line, i, 1); m=top()
          if (m=="C") { if (substr(line, i, 2)=="#>") { pop(); out=out "#>"; i+=2; continue } out=out c; i++; continue }
          if (m=="S") { out=out c; i++; if (c=="\x27") { if (substr(line, i, 1)=="\x27") { out=out c; i++ } else pop() } continue }
          if (m=="D") {
            if (c=="`") { out=out substr(line, i, 2); i+=2; continue }
            if (c=="$" && substr(line, i+1, 1)=="(") { out=out "$("; push("P"); pd[sp]=1; i+=2; continue }
            out=out c; i++
            if (c=="\"") { if (substr(line, i, 1)=="\"") { out=out c; i++ } else pop() }
            continue
          }
          if (c=="`") { out=out substr(line, i, 2); i+=2; continue }
          if (c=="\x27") { push("S"); out=out c; i++; continue }
          if (c=="\"") { push("D"); out=out c; i++; continue }
          if (c=="#" && wst(out)) { out=out substr(line, i); break }
          if (c=="<" && substr(line, i+1, 1)=="#" && wst(out)) { push("C"); out=out "<#"; i+=2; continue }
          if (c=="(") { if (m=="P") pd[sp]++; out=out c; i++; continue }
          if (c==")") { if (m=="P") { pd[sp]--; if (pd[sp]<=0) pop() } out=out c; i++; continue }
          if (c=="@" && (substr(line, i+1, 1)=="\x27" || substr(line, i+1, 1)=="\"") && substr(line, i+2) ~ /^[ \t]*$/) {
            hq=substr(line, i+1, 1); push("H"); out=out " HERESTRING"; i=n+1; continue
          }
          if (c=="<" && match(substr(line, i), /^<<-?[ \t]*["\x27]?[A-Za-z_][A-Za-z0-9_]*["\x27]?/)) {
            mm=substr(line, i, RLENGTH); w=mm; gsub(/<<-?[ \t]*["\x27]?/, "", w); gsub(/["\x27]$/, "", w)
            expand = (mm ~ /["\x27]/) ? 0 : 1; term=w; skip=1
            out=out " HEREDOC " substr(line, i+RLENGTH); i=n+1; continue
          }
          out=out c; i++
        }
        print out
      }')"
    return 0
  fi
  if [[ "$1" != *"<<"* ]]; then REPLY="$1"; return 0; fi
  # Furos 5 (itens 3 e 4), na passada dos heredocs (FW_HDMODE=1, a mais, sobre o texto com o tab de verdade): o <<- só
  # tira os tabs do começo (com espaços antes, o marcador não fecha), e o corpo só começa depois da linha em que fecham
  # a aspa, a crase e o $( abertos depois do << , e a \ do fim da linha (conferido no bash 5.3 em 2026-11-18: cat <<X 'a,
  # b', X e o comando seguinte roda). Na passada de sempre (0) a leitura é a dos furos 4, e o awk só avisa (a última
  # linha \x0f) que o corpo esperaria: aí a passada dos heredocs roda também (FW_HD2).
  REPLY="$(printf '%s\n' "$1" | awk -v mode="$FW_HDMODE" '
    function push(m) { st[++sp]=m; pd[sp]=0 }
    function pop() { if (sp>0) sp-- }
    function top() { return (sp>0) ? st[sp] : "N" }
    function wstart(o,   l) { if (o=="") return 1; l=substr(o, length(o), 1); return index(" \t;&|", l) > 0 }
    function arith_end(s, i,   d, k, ch) { d=0; for (k=i; k<=length(s); k++) { ch=substr(s, k, 1); if (ch=="(") d++; else if (ch==")") { d--; if (d==0) return k } } return 0 }
    BEGIN { sp=0; nh=0; hi=0; body=0; defer=0 }
    END { if (defer && !mode) print "\x0f" }
    {
      line=$0; cont=0
      if (body) {
        # no <<- o bash tira os tabs do começo. Na passada de sempre o tab chega como espaço, e os dois saem; na dos
        # heredocs, só o tab
        t=line; if (hd[hi]) { if (mode) sub(/^\t+/, "", t); else sub(/^[ \t]+/, "", t) }
        if (t==ht[hi]) { hi++; if (hi>nh) { body=0; nh=0; hi=0 } next }
        if (!hq[hi] && (index(line, "$(") || index(line, "`"))) print " HEREDOC_SUBST "
        next
      }
      out=""; i=1; n=length(line)
      while (i<=n) {
        c=substr(line, i, 1); m=top()
        if (m=="S") { out=out c; if (c=="\x27") pop(); i++; continue }
        if (m=="A") { if (c=="\\") { out=out substr(line, i, 2); i+=2; continue } out=out c; if (c=="\x27") pop(); i++; continue }
        if (m=="D") {
          if (c=="\\") { out=out substr(line, i, 2); i+=2; continue }
          if (c=="\"") { out=out c; pop(); i++; continue }
          if (c=="`") { out=out c; push("B"); i++; continue }
          if (c=="$" && substr(line, i+1, 1)=="(") { out=out "$("; push("P"); pd[sp]=1; i+=2; continue }
          out=out c; i++; continue
        }
        if (c=="\\") { if (i==n) cont=1; out=out substr(line, i, 2); i+=2; continue }
        if (c=="$" && substr(line, i+1, 1)=="$") { out=out "$$"; i+=2; continue }
        if (c=="$" && substr(line, i+1, 1)=="\x27") { push("A"); out=out "$\x27"; i+=2; continue }
        if (c=="\x27") { push("S"); out=out c; i++; continue }
        if (c=="\"") { push("D"); out=out c; i++; continue }
        if (c=="`") { out=out c; if (m=="B") pop(); else push("B"); i++; continue }
        if (c=="#" && wstart(out)) { out=out substr(line, i); break }
        if ((c=="$" && substr(line, i+1, 2)=="((") || (c=="(" && substr(line, i+1, 1)=="(")) {
          k=arith_end(line, (c=="$") ? i+1 : i)
          if (k==0) { out=out substr(line, i); break }
          out=out substr(line, i, k-i+1); i=k+1; continue
        }
        if (c=="$" && substr(line, i+1, 1)=="(") { out=out "$("; push("P"); pd[sp]=1; i+=2; continue }
        if (c=="(") { if (m=="P") pd[sp]++; out=out c; i++; continue }
        if (c==")") { if (m=="P") { pd[sp]--; if (pd[sp]<=0) pop() } out=out c; i++; continue }
        if (c=="<" && substr(line, i+1, 1)=="<") {
          if (substr(line, i+2, 1)=="<") { out=out " HERESTRING "; i+=3; continue }
          j=i+2; dash=0
          if (substr(line, j, 1)=="-") { dash=1; j++ }
          while (j<=n && (substr(line, j, 1)==" " || substr(line, j, 1)=="\t")) j++
          w=""; q=0
          while (j<=n) {
            d=substr(line, j, 1)
            if (index(" \t;&|()<>", d)) break
            if (d=="$" && substr(line, j+1, 1)=="\"") { j++; continue }
            if (d=="$" && substr(line, j+1, 1)=="\x27") {
              q=1; j+=2
              while (j<=n && substr(line, j, 1)!="\x27") { if (substr(line, j, 1)=="\\") j++; w=w substr(line, j, 1); j++ }
              j++; continue
            }
            if (d=="\x27") {
              q=1; rest=substr(line, j+1); k=index(rest, "\x27")
              if (!k) { w=w rest; j=n+1; break }
              w=w substr(rest, 1, k-1); j+=k+1; continue
            }
            if (d=="\"") {
              q=1; j++
              while (j<=n && substr(line, j, 1)!="\"") { if (substr(line, j, 1)=="\\") j++; w=w substr(line, j, 1); j++ }
              j++; continue
            }
            if (d=="\\") { q=1; w=w substr(line, j+1, 1); j+=2; continue }
            w=w d; j++
          }
          if (w=="") { out=out "<<"; i+=2; continue }
          nh++; ht[nh]=w; hd[nh]=dash; hq[nh]=q; hs[nh]=sp
          out=out " HEREDOC "; i=j; continue
        }
        out=out c; i++
      }
      print out
      if (nh>0 && !body) {
        # a aspa, a crase ou o $( aberto depois do primeiro << , ou a \ no fim: o comando continua na linha seguinte
        if (sp > hs[1] || cont) { defer=1; if (!mode) { body=1; hi=1 } }
        else { body=1; hi=1 }
      }
    }')"
  if [[ "$REPLY" == *$'\x0f' ]]; then
    FW_HD2=1; REPLY="${REPLY%$'\x0f'}"
    while [[ "$REPLY" == *$'\n' ]]; do REPLY="${REPLY%$'\n'}"; done
  fi
  return 0
}

# ---------- a expansão de chaves do bash (só na passada F, no bash; furo 1) ----------
# git push origin {x,+main} é git push origin x +main para o bash, e HEAD:{main,x}, x{,:main}, +mai{n..n} e
# {git,push,origin,+main} também. A main corta no { e no } e lê outro comando. Na passada fiel, depois do corte no ( e
# no ), cada palavra com uma expansão de chaves (sem aspas, sem \ antes, fora do ${…}, com uma vírgula no primeiro
# nível ou uma sequência a..b[..passo]) vira as palavras que o bash gera, na mesma ordem. As chaves do valor de uma
# atribuição (o bash não as expande) já estão protegidas. Mais de 1024 palavras numa só: pergunta.
BRACE_LIMIT=1024; BRACE_BIG=0
RE_BRACE_CAND='\{[^[:space:]]*(,|\.\.)'
RE_SEQ_NUM='^([-+]?[0-9]+)\.\.([-+]?[0-9]+)(\.\.([-+]?[0-9]+))?$'
RE_SEQ_CHR='^([A-Za-z])\.\.([A-Za-z])(\.\.([-+]?[0-9]+))?$'
BF_PRE=""; BF_POST=""; BF_ALTS=(); BW=()
fw_int() { local x="$1" s=1; [[ "$x" == -* ]] && s=-1; x="${x#[-+]}"; REPLY=$(( s * 10#$x )); return 0; }
brace_seq() {   # $1 = o texto entre as chaves; 0 = é uma sequência (BF_ALTS)
  local b="$1" a z st=1 cnt k v w=0 ch hx sa sz ss
  BF_ALTS=()
  if [[ "$b" =~ $RE_SEQ_NUM ]]; then
    sa="${BASH_REMATCH[1]}"; sz="${BASH_REMATCH[2]}"; ss="${BASH_REMATCH[4]}"
    if (( ${#sa} > 9 || ${#sz} > 9 || ${#ss} > 9 )); then BRACE_BIG=1; return 1; fi
    fw_int "$sa"; a=$REPLY; fw_int "$sz"; z=$REPLY
    if [[ -n "$ss" ]]; then fw_int "$ss"; st=$REPLY; fi
  elif [[ "$b" =~ $RE_SEQ_CHR ]]; then
    printf -v a '%d' "'${BASH_REMATCH[1]}"; printf -v z '%d' "'${BASH_REMATCH[2]}"; ss="${BASH_REMATCH[4]}"
    if [[ -n "$ss" ]]; then if (( ${#ss} > 9 )); then BRACE_BIG=1; return 1; fi; fw_int "$ss"; st=$REPLY; fi
    w=-1
  else
    return 1
  fi
  if (( st < 0 )); then st=$(( -st )); fi
  if (( st == 0 )); then st=1; fi
  cnt=$(( (a > z ? a - z : z - a) / st + 1 ))
  if (( cnt + BRACE_WORDS > BRACE_LIMIT )); then BRACE_BIG=1; return 1; fi   # o teto é o da passada inteira
  # números com zero à esquerda saem todos com a mesma largura
  if (( w == 0 )) && [[ "${sa#[-+]}" == 0?* || "${sz#[-+]}" == 0?* ]]; then w=$(( ${#sa} > ${#sz} ? ${#sa} : ${#sz} )); fi
  v=$a
  for (( k=0; k<cnt; k++ )); do
    if (( w < 0 )); then printf -v hx '%x' "$v"; printf -v ch "\\x$hx"; BF_ALTS+=("$ch")
    elif (( w > 0 )); then printf -v ch "%0${w}d" "$v"; BF_ALTS+=("$ch")
    else BF_ALTS+=("$v"); fi
    if (( a <= z )); then v=$(( v + st )); else v=$(( v - st )); fi
  done
  return 0
}
brace_find() {   # $1 = palavra; 0 = achou a primeira expansão (BF_PRE, BF_ALTS, BF_POST)
  # Uma varredura só, com uma pilha dos { abertos: cada } fecha o { do topo (cl), e cada vírgula vai para o { do topo
  # (cm, as do primeiro nível dele). Depois, o primeiro par válido pela esquerda (com vírgula, ou uma sequência) é o que
  # o bash expande. Antes, cada { percorria o resto da palavra atrás do } que fecha: com 64 { sem fechar, 200 palavras
  # levavam 15 s (revisão do a501aef).
  local w="$1" n=${#1} i=0 j d c k p close
  local -a stk=() cl=() cm=()
  while (( i < n )); do
    c="${w:i:1}"
    case "$c" in
      '\') i=$((i+2)); continue;;
      '$')
        if [[ "${w:i+1:1}" == '{' ]]; then                          # ${…}: não é expansão de chaves
          d=0; j=$((i+1))
          while (( j < n )); do
            c="${w:j:1}"
            # o caractere escapado não conta (${x#\}} fecha no segundo }; revisão do bf4e775: sem o pulo, o } escapado
            # fechava o ${ e o seguinte fechava a chave de fora no lugar errado)
            if [[ "$c" == '\' ]]; then j=$((j+2)); continue; fi
            if [[ "$c" == '{' ]]; then d=$((d+1)); elif [[ "$c" == '}' ]]; then d=$((d-1)); if (( d == 0 )); then break; fi; fi
            j=$((j+1))
          done
          i=$((j+1)); continue
        fi;;
      '{') stk+=("$i");;
      ',') if (( ${#stk[@]} > 0 )); then p=${stk[${#stk[@]}-1]}; cm[p]+="$i "; fi;;
      '}') if (( ${#stk[@]} > 0 )); then p=${stk[${#stk[@]}-1]}; unset 'stk[${#stk[@]}-1]'; cl[p]=$i; fi;;
    esac
    i=$((i+1))
  done
  for p in "${!cl[@]}"; do                                          # os índices saem em ordem crescente
    close=${cl[p]}
    if [[ -n "${cm[p]-}" ]]; then
      BF_PRE="${w:0:p}"; BF_POST="${w:close+1}"; BF_ALTS=(); k=$((p+1))
      for c in ${cm[p]} "$close"; do BF_ALTS+=("${w:k:c-k}"); k=$((c+1)); done
      return 0
    fi
    if brace_seq "${w:p+1:close-p-1}"; then BF_PRE="${w:0:p}"; BF_POST="${w:close+1}"; return 0; fi
  done
  return 1
}
BRACE_WORD_MAX=256; BRACE_CHARS_MAX=16384
# O BRACE_OPENS (os { lidos) zera no reset_state com os outros contadores; o BRACE_MSG_DONE, não: a mensagem do teto vai
# uma vez por chamada do hook.
BRACE_WORDS=0; BRACE_CHARS=0; BRACE_OPENS=0; BRACE_MSG_DONE=0
brace_expand_word() {   # $1 = palavra; BW = as palavras geradas, na ordem do bash
  # Uma pilha (a última posição é a próxima): sem recopiar a lista a cada passo. Tetos (revisão do a88760e, 20 chaves
  # de 40 letras levavam 15 s): palavra de mais de 256 caracteres na pilha, ou cerca de 1.024 palavras (contando os
  # passos da expansão, as palavras intermediárias também) ou 16 KB gerados na passada inteira (BRACE_WORDS/BRACE_CHARS),
  # param a expansão e perguntam; o que sobrou é conferido como
  # está. Revisão do 31be275: com o teto por palavra, 220 palavras de 512 levavam 60 s, e o hook que estoura o tempo
  # perde o ask.
  local -a work=("$1") outw=()
  local w k
  if (( BRACE_BIG )); then BW=("$1"); return 0; fi   # já passou do teto: não expande mais nada nesta passada
  while (( ${#work[@]} > 0 )); do
    w="${work[${#work[@]}-1]}"; unset 'work[${#work[@]}-1]'
    if (( ${#w} > BRACE_WORD_MAX )); then BRACE_BIG=1; outw+=("$w"); continue; fi
    if brace_find "$w"; then
      for (( k=${#BF_ALTS[@]}-1; k>=0; k-- )); do
        work+=("$BF_PRE${BF_ALTS[k]}$BF_POST"); BRACE_CHARS=$(( BRACE_CHARS + ${#BF_PRE} + ${#BF_ALTS[k]} + ${#BF_POST} ))
      done
      BRACE_WORDS=$(( BRACE_WORDS + ${#BF_ALTS[@]} ))
      if (( BRACE_WORDS > BRACE_LIMIT || BRACE_CHARS > BRACE_CHARS_MAX )); then
        BRACE_BIG=1; for (( k=${#work[@]}-1; k>=0; k-- )); do outw+=("${work[k]}"); done; break
      fi
    else
      outw+=("$w")
    fi
  done
  BW=("${outw[@]+"${outw[@]}"}")
  return 0
}
# Furos 5, item 7: a sequência numérica pura ({1..1025}, sem nada antes nem depois na palavra) que passaria do teto não
# conta nele e vira só o primeiro e o último número. Ela só gera números: não forma refspec, opção, nome de programa nem
# caminho, e nenhuma regra olha um número. O que muda é a quantidade de argumentos, que só pode diminuir: de N (3 ou
# mais) para 2. Com 1 ou 2 números, ela é expandida como sempre (e passa do teto como na main): na revisão do a0e94aa,
# {5..5} virava "5 5", e a palavra a mais deslocava o programa depois do timeout/env -u/nice -n (echo {1..1024};
# timeout {5..5} bash -c 'git push …' passava). Com 3 ou mais, quem consome um valor ou dois depois do primeiro número
# cai num número no bash e, no máximo, num comando de verdade na leitura compacta (o lado fechado). Acima de 1.000.000 de
# números, também como sempre (pergunta). Abaixo do teto, ela é expandida como antes. Ver a nota dos furos 5.
RE_SEQ_PURE='^\{([-+]?[0-9]{1,9})\.\.([-+]?[0-9]{1,9})(\.\.([-+]?[0-9]{1,9}))?\}$'
SEQ_COMPACT_MAX=1000000
seq_compact() {   # $1 = a palavra (casou com o RE_SEQ_PURE); 0 = passaria do teto (REPLY = o primeiro e o último número)
  local sa sz ss a z st=1 cnt w=0 last
  [[ "$1" =~ $RE_SEQ_PURE ]] || return 1
  sa="${BASH_REMATCH[1]}"; sz="${BASH_REMATCH[2]}"; ss="${BASH_REMATCH[4]}"
  fw_int "$sa"; a=$REPLY; fw_int "$sz"; z=$REPLY
  if [[ -n "$ss" ]]; then fw_int "$ss"; st=$REPLY; fi
  if (( st < 0 )); then st=$(( -st )); fi
  if (( st == 0 )); then st=1; fi
  cnt=$(( (a > z ? a - z : z - a) / st + 1 ))
  # a quantidade nunca cresce: com menos de 3 números, e com mais de 1.000.000, a expansão de sempre (revisão do a0e94aa)
  if (( cnt < 3 || cnt > SEQ_COMPACT_MAX )); then return 1; fi
  if (( cnt + BRACE_WORDS <= BRACE_LIMIT && BRACE_CHARS + cnt * 11 <= BRACE_CHARS_MAX )); then return 1; fi
  if (( a <= z )); then last=$(( a + (cnt - 1) * st )); else last=$(( a - (cnt - 1) * st )); fi
  if [[ "${sa#[-+]}" == 0?* || "${sz#[-+]}" == 0?* ]]; then w=$(( ${#sa} > ${#sz} ? ${#sa} : ${#sz} )); fi
  if (( w > 0 )); then printf -v REPLY "%0${w}d %0${w}d" "$a" "$last"; else REPLY="$a $last"; fi
  return 0
}
fw_brace_text() {   # $1 = o texto (um comando por linha); REPLY = o texto com as expansões de chaves feitas
  local t="$1" out="" ln tok nl ob
  # o bloco da variante (furos 5, item 5): o que ela expande não conta nos tetos da leitura de sempre; ela tem um teto
  # próprio na passada inteira (FW_VAR_WORDS), e passando dele, ou do teto de uma vez, a variante sai sem pergunta
  local invar=0 vout="" sw sc so sb
  if ! [[ "$t" =~ $RE_BRACE_CAND ]]; then REPLY="$t"; return 0; fi
  while IFS= read -r ln; do
    if [[ "$ln" == "$VSTART" ]]; then
      invar=1; vout=""; sw=$BRACE_WORDS; sc=$BRACE_CHARS; so=$BRACE_OPENS; sb=$BRACE_BIG; out+="$ln"$'\n'; continue
    elif [[ "$ln" == "$VEND" ]]; then
      if (( BRACE_BIG && ! sb )) || (( FW_VAR_WORDS + BRACE_WORDS - sw > BRACE_LIMIT )); then vout=""
      else FW_VAR_WORDS=$(( FW_VAR_WORDS + BRACE_WORDS - sw )); fi
      BRACE_WORDS=$sw; BRACE_CHARS=$sc; BRACE_OPENS=$so; BRACE_BIG=$sb
      out+="$vout$ln"$'\n'; invar=0; continue
    fi
    if [[ "$ln" =~ $RE_BRACE_CAND ]]; then
      local -a tks=(); read -r -a tks <<<"$ln" || true
      nl=""
      for tok in "${tks[@]+"${tks[@]}"}"; do
        if [[ "$tok" == *'{'* ]]; then
          # muitas chaves numa palavra, ou no comando, deixariam a busca lenta: pergunta em vez de expandir. As chaves sem
          # fechar não geram palavra e não somavam no contador: 200 palavras de 64 { levavam 35 s (revisão do a501aef)
          ob="${tok//[^\{]/}"; BRACE_OPENS=$(( BRACE_OPENS + ${#ob} ))
          if (( BRACE_BIG || ${#ob} > 64 || ${#tok} > BRACE_WORD_MAX || BRACE_OPENS > BRACE_LIMIT )); then
            BRACE_BIG=1; nl+=" $tok"; continue
          fi
          if [[ "$tok" =~ $RE_SEQ_PURE ]] && seq_compact "$tok"; then nl+=" $REPLY"; continue; fi
          brace_expand_word "$tok"; nl+=" ${BW[*]+"${BW[*]}"}"
        else nl+=" $tok"; fi
      done
      if (( invar )); then vout+="$nl"$'\n'; else out+="$nl"$'\n'; fi
    else
      if (( invar )); then vout+="$ln"$'\n'; else out+="$ln"$'\n'; fi
    fi
  done <<<"$t"
  # Passou do teto: a passada nova para (o analyze liga o FW_STOP), e os furos desta etapa no resto do comando não são
  # conferidos. A mensagem vai na frente de qualquer motivo já guardado (revisão do a501aef: com um "dotnet run" antes,
  # quem lia a pergunta pensava que era um teste do app), uma vez por chamada do hook.
  if (( BRACE_BIG && ! BRACE_MSG_DONE )); then
    BRACE_MSG_DONE=1
    ask_front "Expansão de chaves grande demais (mais de 64 chaves ou de $BRACE_WORD_MAX caracteres numa palavra; no comando inteiro, mais de $BRACE_LIMIT chaves, cerca de $BRACE_LIMIT palavras contando os passos da expansão, ou 16 KB gerados): o hook para de conferir o comando por esta leitura; confira o que vai rodar."
  fi
  REPLY="$out"
  return 0
}
fw_brace_close() {   # $1 = texto, $2 = posição logo depois do "${"; REPLY = posição do } que fecha, ou -1
  local t="$1" i="$2" n=${#1} d=1 c
  while (( i < n )); do
    c="${t:i:1}"
    if [[ "$c" == '{' ]]; then d=$((d+1)); elif [[ "$c" == '}' ]]; then d=$((d-1)); if (( d == 0 )); then REPLY=$i; return 0; fi; fi
    i=$((i+1))
  done
  REPLY=-1
  return 0
}

# Um nível de comando dentro de outro (bash -c, powershell -Command, o texto do pipe, $(...)) recebe o
# ambiente do programa de fora: o prefixo dele (SEG_PRE) vira exportado ali dentro. Na saída, o EXPV e o
# SEG_PRE voltam ao que eram (o export lá dentro não chega ao comando de fora). As variáveis bv_* são
# locais do analyze.
bash_view_enter() {
  local k
  for k in "${!EXPV[@]}"; do bv_exp[$k]="${EXPV[$k]}"; done
  for k in "${!SEG_PRE[@]}"; do bv_pre[$k]="${SEG_PRE[$k]}"; EXPV[$k]="${SEG_PRE[$k]}"; done
  SEG_PRE=()
  return 0
}
bash_view_leave() {
  local k
  EXPV=(); for k in "${!bv_exp[@]}"; do EXPV[$k]="${bv_exp[$k]}"; done
  SEG_PRE=(); for k in "${!bv_pre[@]}"; do SEG_PRE[$k]="${bv_pre[$k]}"; done
  return 0
}
SECRET_SEEN=""; TOUCHER_SEEN=""
EFFECTIVE_BRANCH=""
CWD_HINT=""
# A branch do git é sempre a da pasta da sessão (com o git switch do comando, EFFECTIVE_BRANCH) ou a do -C, como
# na main: o cd para outra pasta no mesmo comando não conta. A leitura do cd (o 6a da etapa "furos 3") foi tirada
# por decisão do Guilherme de 2026-11-16, depois de três revisões achando um jeito novo de esconder o cd; para
# trabalhar em outra pasta, use git -C <pasta>. Ficou, porque só fecha: com vários -C (git -C <main> -C . commit)
# o git vai de um para o outro, e a branch do caminho inteiro também conta (ver o check_git).
# Furos 5, item 2: o cd para a pasta da main no mesmo comando (com a sessão numa etapa/, cd <a main> && git commit
# caía na main). Só fecha, ao contrário do 6a tirado em 16/11 (que abria): o check_git roda como sempre e, para cada
# pasta de um cd do comando (CD_DIRS), mais uma vez com o git saindo dela (GIT_BASE, a pasta antes dos -C), com o estado
# guardado. Basta uma conferência negar. Esconder o cd ou fazê-lo não rodar volta ao que a main decide, e não a
# um comando liberado; o cd que não roda (false && cd <a main>; git commit) nega a mais.
CDG=()
c_git() {   # $@ = as pastas do -C; REPLY = nada; o comando git fica no array CDG (depois da pasta do cd, se houver)
  CDG=("${G[@]}")
  local p; for p in "${GIT_BASE[@]+"${GIT_BASE[@]}"}" "$@"; do CDG+=(-C "$p"); done
  return 0
}
current_branch() {   # $@ = as pastas do -C (nenhuma: a pasta da sessão)
  local b=""
  if (( $# == 0 && ${#GIT_BASE[@]} == 0 )) && [[ -n "$EFFECTIVE_BRANCH" ]]; then REPLY="$EFFECTIVE_BRANCH"; return 0; fi
  c_git "$@"
  b="$("${CDG[@]}" branch --show-current 2>/dev/null || true)"
  REPLY="$b"
}
merge_in_progress() { c_git; "${CDG[@]}" rev-parse -q --verify MERGE_HEAD >/dev/null 2>&1; }
IRACING_SEEN=""   # a consulta ao tasklist custa caro: uma vez por chamada do hook (as passadas a mais repetem)
iracing_running() {
  if [[ -z "$IRACING_SEEN" ]]; then
    IRACING_SEEN=0
    if command -v tasklist.exe >/dev/null 2>&1 && tasklist.exe //FO CSV //NH 2>/dev/null | grep -qi 'iRacingSim'; then IRACING_SEEN=1; fi
  fi
  [[ "$IRACING_SEEN" == 1 ]]
}
remote_url() {
  local r="$1"
  if [[ "$r" == *"://"* || "$r" == *"@"*":"* ]]; then REPLY="$r"; return 0; fi
  REPLY="$("${G[@]}" remote get-url "$r" 2>/dev/null || true)"
}
remote_url_c() {   # $1 = remoto, $2.. = as pastas do -C; o remoto na pasta do -C (vazio sem -C)
  local r="$1"; shift
  REPLY=""
  if [[ "$r" == *"://"* || "$r" == *"@"*":"* ]]; then return 0; fi
  (( $# > 0 || ${#GIT_BASE[@]} > 0 )) || return 0
  c_git "$@"
  REPLY="$("${CDG[@]}" remote get-url "$r" 2>/dev/null || true)"
}

# ---------- linhas continuadas e heredocs ----------
join_continuations() {
  local t="$1"
  t="${t//$'\\\n'/ }"      # bash: barra no fim da linha
  t="${t//$'`\n'/ }"       # PowerShell: crase no fim da linha
  REPLY="$t"
}
strip_heredocs() {
  # Só chama o awk se houver marcador (cada processo custa caro no Windows).
  if [[ "$1" != *"<<"* && "$1" != *'@"'* && "$1" != *"@'"* ]]; then REPLY="$1"; return 0; fi
  REPLY="$(printf '%s\n' "$1" | awk '
    function quote_open_before(s, pos,   i, c, n, last_dq, last_sub) {
      n=0; last_dq=0; last_sub=0
      for (i=1; i<pos; i++) { c=substr(s,i,1); if (c=="\"") { n++; last_dq=i } }
      if (n % 2 == 0) return 0
      last_sub = 0
      for (i=1; i<pos-1; i++) if (substr(s,i,2)=="$(") last_sub=i
      return (last_sub > last_dq) ? 0 : 1
    }
    # Corpo que executa: heredoc com o marcador sem aspas (<<FIM) com $( ou crase, e here-string
    # @"..."@ com $(. Ele some como os outros, mas deixa HEREDOC_SUBST para o hook negar.
    BEGIN { skip=0; term=""; ps=0; expand=0; psexp=0 }
    {
      if (skip) {
        t=$0; gsub(/^[ \t]+|[ \t]+$/, "", t); if (t==term) { skip=0; next }
        if (expand && (index($0, "$(") || index($0, "`"))) print " HEREDOC_SUBST "
        next
      }
      if (ps)   {
        if ($0 ~ /^[ \t]*["\x27]@/) { ps=0; sub(/^[ \t]*["\x27]@/, ""); print; next }
        if (psexp && index($0, "$(")) print " HEREDOC_SUBST "
        next
      }
      line=$0
      if (match(line, /<<-?[ \t]*["\x27]?[A-Za-z_][A-Za-z0-9_]*["\x27]?/) && !quote_open_before(line, RSTART)) {
        m=substr(line, RSTART, RLENGTH); w=m; gsub(/<<-?[ \t]*["\x27]?/, "", w); gsub(/["\x27]$/, "", w)
        expand = (m ~ /["\x27]/) ? 0 : 1
        term=w; skip=1; print substr(line, 1, RSTART-1) " HEREDOC " substr(line, RSTART+RLENGTH); next
      }
      if (line ~ /@["\x27][ \t]*$/) { ps=1; psexp = (line ~ /@"[ \t]*$/) ? 1 : 0; sub(/@["\x27][ \t]*$/, " HERESTRING", line); print line; next }
      print line
    }')"
}

# ---------- tira o texto entre aspas (rápido: pula até a próxima aspa) ----------
QS=()
QT=()   # o tipo de aspa de cada QSTRn (" ou '): a crase só é escape entre aspas duplas
SUBS=()
strip_quotes() {
  local rest="$1" out="" pre content q seg
  while [[ -n "$rest" ]]; do
    pre="${rest%%[\"\']*}"
    out+="$pre"; rest="${rest:${#pre}}"
    [[ -z "$rest" ]] && break
    q="${rest:0:1}"; rest="${rest:1}"; content=""
    if [[ "$q" == '"' ]]; then
      while :; do
        seg="${rest%%\"*}"
        if [[ "$seg" == "$rest" ]]; then content+="$rest"; rest=""; break; fi   # aspa sem fechar
        rest="${rest:${#seg}+1}"
        if [[ "$seg" == *'\' || "$seg" == *'`' ]]; then content+="${seg:0:${#seg}-1}\""; continue; fi
        content+="$seg"; break
      done
    else
      while :; do
        seg="${rest%%\'*}"
        if [[ "$seg" == "$rest" ]]; then content+="$rest"; rest=""; break; fi
        rest="${rest:${#seg}+1}"
        if [[ "${rest:0:1}" == "'" ]]; then content+="$seg'"; rest="${rest:1}"; continue; fi
        content+="$seg"; break
      done
    fi
    # Sem espaços em volta: g"it" vira gQSTR0 e é pego como nome montado.
    QS+=("$content"); QT+=("$q"); out+="QSTR$(( ${#QS[@]} - 1 ))"
    if [[ "$q" == '"' && "$content" == *'$('* ]]; then local inner="${content#*\$(}"; SUBS+=("${inner%)*}"); fi
  done
  STRIPPED="$out"
}
expand() {      # REPLY = conteúdo de QSTRn, ou o próprio token
  if [[ "$1" =~ ^QSTR([0-9]+)$ ]]; then REPLY="${QS[10#${BASH_REMATCH[1]}]-}"; else REPLY="$1"; fi
}
expand_inline() {   # troca cada QSTRn pelo texto, montando por pedaços: sem ${x/a/b} (o & do texto) e
  local t="$1" out="" m n   # sem reler o que já entrou (um "QSTR0" dentro das aspas dava laço)
  while [[ "$t" =~ QSTR([0-9]+) ]]; do
    m="${BASH_REMATCH[0]}"; n="${BASH_REMATCH[1]}"
    out+="${t%%"$m"*}${QS[10#$n]-}"
    t="${t#*"$m"}"
  done
  REPLY="$out$t"
}
# ---------- a segunda passada: o nome como o Windows e o PowerShell o leem (só nega) ----------
# A crase do PowerShell some (g`it e "g`it" são o git; só na ferramenta PowerShell), e o git.cmd e o
# GIT.BAT são roteiros com o nome de um programa vigiado. Cortados na primeira passada, herdavam as
# isenções feitas para o programa de verdade (sexta revisão de 2026-11-15). Agora a primeira passada é a
# da main; quando o nome lido difere (ALIAS_HIT), o comando é conferido de novo com o nome trocado
# (ALIAS_MODE=1). Essa passada só nega ou pergunta: nela não vale nenhuma regra que libera pelo nome (a
# chave no dotnet/installertool, a leitura de logs\, o command -v, o timeout /t, o roteiro
# com heredoc, as variáveis do env, o cd e a branch do git switch), e o estado que ela mexe volta ao que
# era (state_restore).
ALIAS_MODE=0; ALIAS_HIT=0
prog_raw() {    # REPLY = basename, minúsculo, sem .exe (como na main)
  expand "$1"; local p="$REPLY"; p="${p##*[\\/]}"; p="${p,,}"; REPLY="${p%.exe}"
}
# O nome como o Windows o lê: sem o ponto e o espaço no fim (git.exe. e "git " são o git) e sem as extensões do
# PATHEXT, quantas houver (git.cmd, git.vbs, git.com, git.exe.cmd: roteiros ou programas com o nome de um vigiado).
RE_PATHEXT='\.(exe|com|cmd|bat|vbs|vbe|js|jse|wsf|wsh|msc|cpl|py|pyw)$'
win_name() {   # $1 = nome em minúsculas; REPLY = o nome sem o fim que o Windows ignora e sem as extensões
  local q="$1"
  while :; do
    while [[ "$q" == *. || "$q" == *' ' ]]; do q="${q%?}"; done
    if [[ "$q" =~ $RE_PATHEXT ]]; then q="${q%.*}"; else break; fi
  done
  REPLY="$q"
  return 0
}
prog_name() {   # REPLY = o prog_raw; na segunda passada, também sem a crase e sem as extensões do PATHEXT
  prog_raw "$1"; local p="$REPLY" q
  expand "$1"; q="$REPLY"
  # a crase some também num PowerShell chamado pela ferramenta Bash (powershell -Command 'g`it push …'), na leitura fiel
  if (( ALIAS_BT )) || { (( FAITHFUL )) && [[ "$SHELL_CTX" == ps ]]; }; then q="${q//\`/}"; fi
  # na leitura fiel do bash, a \ do nome some (g\it é o git; furos 4): o nome lido difere, e a segunda passada o confere
  if (( FAITHFUL )) && [[ "$SHELL_CTX" == bash ]]; then q="${q//\\/}"; fi
  q="${q##*[\\/]}"; q="${q,,}"; win_name "$q"; q="$REPLY"
  if (( ALIAS_MODE )); then REPLY="$q"; else [[ "$q" != "$p" ]] && ALIAS_HIT=1; REPLY="$p"; fi
  return 0
}
# O caminho como o Windows o abre: sem diferença de maiúsculas, com / no lugar da \, sem as partes . e .., e
# sem o ponto e o espaço no fim de cada parte (…\Documentos\x\..\PitWallHUD e …\PITWALLHUD.\ são a pasta real;
# …\PitWallHUD\logs\..\settings.json não é leitura de logs\). As conferências da pasta real e das travas olham o
# texto como veio e também este; basta um casar.
norm_path() {   # $1 = caminho; REPLY = o caminho normalizado
  local p="${1,,}" seg lead="" o
  local -a parts=() out=()
  p="${p//\\//}"
  [[ "$p" == /* ]] && lead="/"
  IFS=/ read -r -a parts <<<"$p" || true
  for seg in "${parts[@]+"${parts[@]}"}"; do
    if [[ "$seg" != . && "$seg" != .. ]]; then while [[ "$seg" == *. || "$seg" == *' ' ]]; do seg="${seg%?}"; done; fi
    case "$seg" in
      ''|.) ;;
      ..) if (( ${#out[@]} > 0 )) && [[ "${out[${#out[@]}-1]}" != .. ]]; then unset 'out[${#out[@]}-1]'; else out+=(..); fi;;
      *) out+=("$seg");;
    esac
  done
  o=""; for seg in "${out[@]+"${out[@]}"}"; do o+="${o:+/}$seg"; done
  REPLY="$lead$o"
  return 0
}
is_reader() {
  case "$1" in cat|type|get-content|gc|more|less|head|tail|sls|select-string|findstr|grep|rg|ls|dir|get-childitem|gci|test-path|get-item|gi|wc|stat) return 0;; esac
  return 1
}
is_secret_toucher() {
  case "$1" in cat|type|get-content|gc|more|less|head|tail|sls|select-string|findstr|grep|rg|cp|copy|copy-item|cpi|mv|move|move-item|mi|base64|certutil|xxd|od|strings|get-item|gi|set-clipboard|scp|curl|invoke-webrequest|iwr|invoke-restmethod|irm) return 0;; esac
  return 1
}
is_writer() {   # $1 = programa; $2.. = argumentos (para o sed, só com -i)
  case "$1" in cp|copy|copy-item|cpi|mv|move|move-item|mi|rm|del|erase|remove-item|ri|rmdir|rd|set-content|sc|add-content|ac|out-file|new-item|ni|tee|tee-object|chmod|icacls|attrib|ren|rename-item) return 0;; esac
  if [[ "$1" == "sed" ]]; then shift; local o; for o in "$@"; do [[ "$o" == -i* || "$o" == --in-place* ]] && return 0; done; fi
  return 1
}

MSG_BASH_VIEW=" (no bash, X=v; sem export não chega ao programa: use X=v programa, export X=v ou env X=v)"
# PITWALL_UPDATE_URL (a quarta, auditoria de 2026-11-23): sem ela, o app procura atualizações no repositório público
# e, achando uma versão maior, baixa e instala o instalador por cima do app de verdade do PC. Vale a porta 1
# (http://127.0.0.1:1/releases, a dos roteiros) ou o servidor de releases falso dos roteiros de atualização, sempre no
# próprio PC. GR-020 (19/12/2026): a variável do endereço da API saiu (o app não tem mais servidor de apoio nem a lê);
# ficam três.
# O endereço no próprio PC, com a porta de 1 a 65535 (sem zero à esquerda): fora disso o Uri.TryCreate do app falha
# (http://127.0.0.1:99999/) e ele cai na produção ou no GitHub.
RE_LOCAL_URL='^https?://(127\.0\.0\.1|localhost)(:(6553[0-5]|655[0-2][0-9]|65[0-4][0-9][0-9]|6[0-4][0-9][0-9][0-9]|[1-5][0-9][0-9][0-9][0-9]|[1-9][0-9]?[0-9]?[0-9]?))?(/|$)'
app_env_view() {   # $1 = env_get|env_get_bash, $2 = o que abre, $3 = o fim da mensagem; nega o que falta
  local get="$1" what="$2" tail="${3-}" miss="" dd suf upd
  "$get" PITWALL_DATA_DIR; dd="$REPLY"; "$get" PITWALL_SDK_SUFFIX; suf="$REPLY"
  "$get" PITWALL_UPDATE_URL; upd="$REPLY"
  [[ -z "$dd" ]] && miss+=" PITWALL_DATA_DIR(pasta temporária)"
  norm_path "$dd"
  [[ -n "$dd" && ( "$dd" =~ $REAL_DATA_RE || "$REPLY" =~ $REAL_DATA_RE ) ]] && deny "$what com PITWALL_DATA_DIR na pasta de dados real"
  if [[ -z "$upd" ]]; then miss+=" PITWALL_UPDATE_URL(http://127.0.0.1:1/releases)"
  elif ! [[ "${upd,,}" =~ $RE_LOCAL_URL ]]; then deny "$what com PITWALL_UPDATE_URL fora do PC ($upd): seriam as atualizações públicas, instaladas por cima do app de verdade"; fi
  [[ "$suf" != "-sim" ]] && miss+=" PITWALL_SDK_SUFFIX=-sim"
  [[ -n "$miss" ]] && deny "$what sem o ambiente de teste:$miss (regra 9)$tail"
  return 0
}
check_app_env() {
  local what="$1"
  app_env_view env_get "$what"
  if (( ! ALIAS_BT )); then app_env_view env_get_bash "$what" "$MSG_BASH_VIEW"; fi
  if iracing_running; then deny "$what com o iRacing aberto (só a corrida de conferência roda com o jogo)"; fi
  ask "Pode rodar? $what vai abrir janela na tela do Guilherme (ambiente de teste conferido). Um teste de tela por vez."
}
check_sim_env() {
  env_get PITWALL_SDK_SUFFIX
  [[ "$REPLY" != "-sim" ]] && deny "SdkSimulator sem PITWALL_SDK_SUFFIX=-sim (escreveria na mesma memória que o jogo)"
  if (( ! ALIAS_BT )); then
    env_get_bash PITWALL_SDK_SUFFIX
    [[ "$REPLY" != "-sim" ]] && deny "SdkSimulator sem PITWALL_SDK_SUFFIX=-sim (escreveria na mesma memória que o jogo)$MSG_BASH_VIEW"
  fi
  if iracing_running; then deny "SdkSimulator com o iRacing aberto"; fi
  return 0
}
classify_target() {   # REPLY = app|sim|lnk|shell|other (na segunda passada, sem a crase e sem .cmd/.bat)
  local t="${1,,}" u
  u="$t"; (( ALIAS_BT )) && u="${u//\`/}"
  # sem o fim que o Windows ignora e sem as extensões do PATHEXT; o .exe e o .dll ficam (o app é pitwallhud.exe)
  while [[ "$u" == *. || "$u" == *' ' ]]; do u="${u%?}"; done
  while [[ "$u" =~ \.(com|cmd|bat|vbs|vbe|js|jse|wsf|wsh|msc|cpl|py|pyw)$ ]]; do u="${u%.*}"; while [[ "$u" == *. || "$u" == *' ' ]]; do u="${u%?}"; done; done
  if (( ALIAS_MODE )); then t="$u"; elif [[ "$u" != "$t" ]]; then ALIAS_HIT=1; fi
  if [[ "$t" == *.lnk ]]; then REPLY=lnk; return 0; fi
  if [[ "$t" =~ pitwall\.app([\\/.]|$) || "$t" =~ pitwallhud(\.exe|\.dll)?$ ]]; then REPLY=app; return 0; fi
  if [[ "$t" =~ sdksimulator ]]; then REPLY=sim; return 0; fi
  local b="${t##*[\\/]}"; b="${b%.exe}"
  case "$b" in git|gh|powershell|pwsh|bash|sh|cmd|wsl|dotnet) REPLY=shell; return 0;; esac
  REPLY=other
}
check_script() {
  local p="${1,,}"; p="${p//\\//}"
  case "$p" in
    *build/publish.ps1) deny "build/publish.ps1 (gerar o instalador é do Guilherme)";;
    *smoke-publish.ps1) deny "smoke-publish.ps1 (faz parte da publicação, que é do Guilherme)";;
    *tools/qa/ensure-bom.ps1|*tools/migracao/check-split.ps1) return 0;;
    *race-launch.ps1) ask "Pode rodar? Corrida de conferência: race-launch.ps1 roda com o jogo aberto e sem -sim, de propósito. Só com o Guilherme pronto para correr.";;
    *) check_script_app "$1";;
  esac
}

# ---------- o roteiro .ps1 fora de tools/qa que abre o app (furos 6) ----------
# No teste na tela da L.26, um .ps1 do scratchpad abria o app com Start-Process e as variáveis dentro dele; o hook só
# via o roteiro e fazia a pergunta genérica ("pode abrir janelas"). Agora, fora do tools/qa de um repositório (a pasta
# acima do tools/ tem .git; os roteiros versionados ficam como antes), o hook lê o arquivo (até SCRIPT_MAX caracteres).
# Se ele cita o app (o PitWallHUD.exe, a .dll, o nome sozinho, o projeto PitWall.App, o atalho), vale a regra do app
# aberto direto: as três variáveis, no roteiro ou no comando, e a pergunta "Pode rodar?" dizendo que ele abre o app.
# Não dá para ler (caminho com variável, arquivo que não existe ou grande demais): pergunta, como antes. Só nega ou
# pergunta: a main já perguntava por todo roteiro fora da lista.
# Limites: a variável definida por Set-Item env:, ou num roteiro chamado por este, não é vista; o nome do app montado
# em pedaços também não.
SCRIPT_MAX=65536
RE_SCRIPT_APP='pitwallhud(\.exe|\.dll|[^-\\/.a-z0-9_]|$)|(^|[^.a-z0-9_-])pitwall\.app(\.dll|[^.a-z0-9_]|$)|pitwall hud\.lnk'
# a atribuição de uma das três no texto: $env:X = v, X=v (num texto), ['X'] = v, @{ X = v }, ('X', v)
RE_SCRIPT_ASSIGN_TAIL=$'[]\'"]*[[:space:]]*[=,][[:space:]]*("[^"]*"|\'[^\']*\'|[^][:space:];,)}"\']*)'
declare -A SCRIPT_FS=()
script_env_get() {   # como o env_get; a variável definida no roteiro vale como definida certa
  case "$1" in
    PITWALL_DATA_DIR) [[ -n "${SCRIPT_FS[$1]-}" ]] && { REPLY="roteiro"; return 0; };;
    PITWALL_UPDATE_URL) [[ -n "${SCRIPT_FS[$1]-}" ]] && { REPLY="http://127.0.0.1:1/"; return 0; };;
    PITWALL_SDK_SUFFIX) [[ -n "${SCRIPT_FS[$1]-}" ]] && { REPLY="-sim"; return 0; };;
  esac
  env_get "$1"
}
script_env_get_bash() {
  [[ -n "${SCRIPT_FS[$1]-}" ]] && { script_env_get "$1"; return 0; }
  env_get_bash "$1"
}
# Furos 6, segunda parte (Guilherme, 23/11, "Recomendados"): o mesmo para o roteiro do bash (bash x.sh, sh x.sh, ./x.sh,
# source x.sh, . x.sh) e do cmd (cmd /c x.cmd, x.bat, x.cmd, call x.bat, Start-Process x.cmd), com $2 = sh ou cmd. Para
# eles, o que não dá para ler e o que não cita o app ficam com a regra de hoje, que é passar sem pergunta (só o .ps1
# perguntava). As formas de definir as variáveis: export X=v e X=v cmd no bash, set X=v e set "X=v" no cmd (o regex
# das atribuições já as lê); o valor com %…% do cmd conta como variável, como o $ do PowerShell e do bash.
script_path() {   # $1 = caminho como veio; REPLY = o caminho com /, a partir do cd do comando ou da pasta da sessão
  local f="${1//\\//}" base ch
  if ! [[ "$f" =~ ^[A-Za-z]:/ || "$f" == /* ]]; then
    base="${SESSION_CWD:-$PWD}"; base="${base//\\//}"
    if [[ -n "$CWD_HINT" ]]; then
      ch="${CWD_HINT//\\//}"
      if [[ "$ch" =~ ^[A-Za-z]:/ || "$ch" == /* ]]; then base="$ch"; else base="$base/$ch"; fi
    fi
    f="$base/$f"
  fi
  REPLY="$f"
}
check_script_app() {   # $1 = o caminho do roteiro, como veio (sem as aspas de fora); $2 = ps (padrão), sh ou cmd
  local s="$1" kind="${2:-ps}" f base ch c="" n v rest re hit bad="" what ps=0
  [[ "$kind" == ps ]] && ps=1
  local generic="Pode rodar? O script $1 pode abrir janelas na tela do Guilherme."
  if [[ "$s" == *['$%`*?~']* || -z "$s" ]]; then
    if (( ps )); then ask "$generic (O hook não lê o roteiro antes: o caminho tem variável.)"; fi
    return 0
  fi
  script_path "$s"; f="$REPLY"
  # Revisão do b50edf1 (DEVE 2): o caminho de rede (//host/…, \\host\…) trava o hook uns 21 s por host no Windows. Não
  # toca no disco: a regra de hoje de cada tipo (o .ps1 pergunta).
  if [[ "$f" == //* ]]; then
    if (( ps )); then ask "$generic (O caminho é de rede: o hook não lê o roteiro antes.)"; fi
    return 0
  fi
  # o roteiro versionado (tools/qa de um repositório): como antes. Também os roteiros do próprio hook (.claude/hooks:
  # a bateria e o comparador citam o app e os valores errados de propósito, e rodam com bash .claude/hooks/x.sh; só para
  # o bash e o cmd: o .ps1 de lá continua lido, como no b50edf1)
  local vre='^(.*)/tools/qa/[^/]+$'; (( ps )) || vre='^(.*)/(tools/qa|\.claude/hooks)/[^/]+$'
  if [[ "${f,,}" =~ $vre ]] && [[ -e "${f:0:${#BASH_REMATCH[1]}}/.git" ]]; then
    if (( ps )); then ask "$generic"; fi
    return 0
  fi
  # o que não é arquivo comum (o /dev/stdin do bash /dev/stdin) fica de fora: a leitura não pode esperar a entrada
  if [[ "${f,,}" == /dev/* || "${f,,}" == /proc/* || ! -f "$f" || ! -r "$f" ]]; then
    if (( ps )); then ask "$generic (O hook não achou o arquivo para ler antes.)"; fi
    return 0
  fi
  { IFS= read -r -N $((SCRIPT_MAX + 1)) c < "$f"; } 2>/dev/null || true
  if (( ${#c} > SCRIPT_MAX )); then
    if (( ps )); then ask "$generic (O roteiro é grande demais para o hook ler antes.)"; fi
    return 0
  fi
  shopt -s nocasematch; hit=0; [[ "$c" =~ $RE_SCRIPT_APP ]] && hit=1; shopt -u nocasematch
  if (( ! hit )); then
    if (( ps )); then ask "$generic"; fi
    return 0
  fi
  SCRIPT_FS=()
  for n in PITWALL_DATA_DIR PITWALL_UPDATE_URL PITWALL_SDK_SUFFIX; do
    # revisão do b50edf1 (NIT 3): com fronteira à esquerda (o MY_PITWALL_UPDATE_URL não conta)
    rest="$c"; re="(^|[^A-Za-z0-9_])$n$RE_SCRIPT_ASSIGN_TAIL"
    while :; do
      shopt -s nocasematch; hit=0; [[ "$rest" =~ $re ]] && hit=1; shopt -u nocasematch
      (( hit )) || break
      v="${BASH_REMATCH[2]}"; rest="${rest#*"${BASH_REMATCH[0]}"}"
      if [[ "$v" == \"*\" || "$v" == \'*\' ]]; then v="${v:1:${#v}-2}"; fi
      [[ -z "$v" || "${v,,}" == '$null' ]] && continue   # a limpeza do fim do roteiro
      case "$n" in
        PITWALL_DATA_DIR)
          norm_path "$v"
          if [[ "$v" =~ $REAL_DATA_RE || "$REPLY" =~ $REAL_DATA_RE ]]; then bad+=" PITWALL_DATA_DIR na pasta de dados real;"; else SCRIPT_FS[$n]=1; fi;;
        PITWALL_UPDATE_URL)
          # revisão do b50edf1 (DEVE 1): o literal que não casa com o RE_LOCAL_URL é errado, também sem o esquema
          # ("api.exemplo.test", "127.0.0.1:1"), como no app_env_view; o valor por variável conta como definido
          if [[ "$v" == *'$'* || "$v" == *%*%* ]]; then SCRIPT_FS[$n]=1
          elif ! [[ "${v,,}" =~ $RE_LOCAL_URL ]]; then bad+=" $n fora do PC ($v);"; else SCRIPT_FS[$n]=1; fi;;
        PITWALL_SDK_SUFFIX)
          if [[ "$v" == -sim || "$v" == *'$'* || "$v" == *%*%* ]]; then SCRIPT_FS[$n]=1; else bad+=" PITWALL_SDK_SUFFIX=$v;"; fi;;
      esac
    done
  done
  what="o roteiro $1 (cita o PitWall HUD, pode abri-lo)"
  [[ -n "$bad" ]] && deny "$what com${bad%;} (regra 9)"
  app_env_view script_env_get "$what"
  if (( ! ALIAS_BT )); then app_env_view script_env_get_bash "$what" "$MSG_BASH_VIEW"; fi
  if iracing_running; then deny "$what com o iRacing aberto (só a corrida de conferência roda com o jogo)"; fi
  ask "Pode rodar? O roteiro $1 cita o PitWall HUD e pode abri-lo na tela do Guilherme (as três variáveis do ambiente de teste aparecem no roteiro ou no comando: confira). Um teste de tela por vez."
}

# ---------- redirecionamentos ----------
# Um token com < ou > fora das aspas é redirecionamento, nunca argumento: 2>&1, >, >>, 1>, 2>, &>,
# *>, <, 2>/dev/null, >arquivo, 2>$null (PowerShell). O alvo vem colado (>f) ou no token seguinte (> f).
RE_REDIR='[<>]'
RE_REDIR_OP='^([<>&]+)(.*)$'
RE_FD='^([0-9]+|&|\*)$'
RE_FD_DUP='^([0-9]+|-)$'
REDIR_OP=""; REDIR_TGT=""
split_redirect() {   # REPLY = palavra colada antes (echo x>f), ou vazio; REDIR_OP e REDIR_TGT
  local t="$1" pre rest
  pre="${t%%[<>]*}"; rest="${t:${#pre}}"
  if [[ "$pre" =~ $RE_FD ]]; then pre=""; fi
  REDIR_OP=""; REDIR_TGT=""
  if [[ "$rest" =~ $RE_REDIR_OP ]]; then REDIR_OP="${BASH_REMATCH[1]}"; REDIR_TGT="${BASH_REMATCH[2]}"; fi
  REPLY="$pre"
}
SEG_STDIN=""   # o alvo do < do comando atual (furos 6, revisão 2: o bash < x.sh lê o roteiro pela entrada)
check_redirect() {   # $1 = operador, $2 = alvo (token)
  local op="$1"; expand_inline "$2"; local tg="$REPLY"
  [[ -z "$tg" ]] && return 0
  if [[ "$op" == '<' ]]; then SEG_STDIN="$tg"; fi
  if [[ "$op" == *'&' && "$tg" =~ $RE_FD_DUP ]]; then return 0; fi   # 2>&1, >&2, <&-: cópia de descritor
  if [[ "$tg" =~ $SECRET_RE ]] && ! [[ "$tg" =~ $ENV_EXAMPLE_RE ]]; then deny "ler, copiar ou enviar chave ou .env ($tg, por redirecionamento)"; fi
  norm_path "$tg"; local tn="$REPLY"
  if [[ "$op" == *'>'* ]]; then
    if [[ "$tg" =~ $GUARD_FILES_RE || "$tn" =~ $GUARD_FILES_RE ]]; then deny "mexer nas travas ($tg): é o Guilherme quem instala"; fi
    if [[ "$tg" =~ $REAL_DATA_RE || "$tn" =~ $REAL_DATA_RE ]]; then deny "a pasta de dados real (só leitura de logs\\ é liberada)"; fi
  elif [[ "$tg" =~ $REAL_DATA_RE ]] && ! [[ "$tg" =~ [\\/]logs([\\/]|$) ]]; then
    deny "a pasta de dados real (só leitura de logs\\ é liberada)"
  elif [[ "$tn" =~ $REAL_DATA_RE ]] && ! [[ "$tn" =~ pitwallhud/logs(/|$) ]]; then
    deny "a pasta de dados real (só leitura de logs\\ é liberada)"
  fi
  return 0
}

# ---------- a regra pelo nome ----------
# Qualquer comando cujo texto (com o que está entre aspas e dentro de $(...)) cite um destes nomes é
# negado, sem diferenciar maiúsculas e ignorando aspas e escapes colados (core."hooks"Path,
# core.hooks`Path, core.hooks^Path). Só o corpo dos heredocs e here-strings fica de fora: o
# strip_heredocs o tira antes, e mensagem de commit ou PR por heredoc pode citar os nomes. Substitui
# as tentativas por forma (NOME=, $env:, Set-Item Env:\..., -c ...), que caíram uma a uma em quatro
# revisões; elas ficam abaixo como camada extra.
# no-veri: o git aceita a abreviação única de opção longa (--no-veri, --no-verif) e o alias com o
# --no-verify; remove-section/rename-section: apagam o [core] inteiro sem citar o core.hooksPath.
RE_GUARD_NAMES='(pitwall_allow_push|git_config_|core\.hookspath|insteadof|include\.path|includeif\.|no-veri|remove-section|rename-section)'
HEREDOC_SEEN=0
check_guard_names() {   # $1 = texto do comando, já sem o corpo dos heredocs
  local t="${1,,}" shown
  t="${t//[\"\'\`\\^]/}"
  if [[ "$t" =~ $RE_GUARD_NAMES ]]; then
    case "${BASH_REMATCH[1]}" in
      no-veri) shown="--no-verify";;
      pitwall_allow_push) shown="PITWALL_ALLOW_PUSH";;
      git_config_) shown="GIT_CONFIG_*";;
      core.hookspath) shown="core.hooksPath";;
      insteadof) shown="insteadOf";;
      *) shown="${BASH_REMATCH[1]}";;
    esac
    deny "cita $shown, que mexe nas travas do push. Para procurar esse texto, use a ferramenta Grep (não passa pelo hook); para mensagem de commit ou PR, use heredoc ou -F/--body-file"
  fi
  return 0
}

# ---------- atribuições e as variáveis das travas ----------
# O PowerShell não diferencia maiúsculas: $env, $Env e $ENV são o mesmo.
RE_ANY_ASSIGN='^(\$[Ee][Nn][Vv]:)?([A-Za-z_][A-Za-z0-9_]*)\+?='
RE_PS_ENV='^\$[Ee][Nn][Vv]:([A-Za-z_][A-Za-z0-9_]*)$'
RE_PS_ENV_ASSIGN='^\$[Ee][Nn][Vv]:([A-Za-z_][A-Za-z0-9_]*)=(.*)$'
RE_ENV_GUARD='ENV:(PITWALL_ALLOW_PUSH|GIT_CONFIG_COUNT|GIT_CONFIG_PARAMETERS|GIT_CONFIG_KEY_[A-Z0-9_]*)'   # contra o token em maiúsculas
check_guard_var() {   # $1 = nome de uma variável atribuída em qualquer posição do comando
  local n="${1^^}"
  if [[ "$n" == PITWALL_ALLOW_PUSH ]]; then deny "PITWALL_ALLOW_PUSH é só do Guilherme, no terminal dele"; fi
  if [[ "$n" == GIT_CONFIG_COUNT || "$n" == GIT_CONFIG_KEY_* || "$n" == GIT_CONFIG_PARAMETERS ]]; then
    deny "$1 (configuração do git pelo ambiente pode desligar o pre-push; use git -c com a chave à vista)"
  fi
  return 0
}

# ---------- & e . do PowerShell com o programa calculado ----------
# Contra o texto sem aspas (o & e o . entre aspas já viraram QSTRn). O & conta se não vem depois de
# outro & nem de > (o && do bash, o 2>&1); o . só no começo de um comando (não o de $x.Length, 1..3,
# ..\x, nem o Join-Path . $x). Texto entre aspas logo depois do "(": nega (& ("git") push,
# .("git") push, & ("pow"+"ershell")). Com $ (variável, $(...), ${x}, também entre parênteses):
# pergunta. Texto entre aspas cujo nome final (depois da última \ ou /) tem $ (& "$git", . "$script",
# & "$(Get-Command git)"): pergunta; & "$env:USERPROFILE\...\dotnet-trace.exe" passa. O . .\x.ps1
# não entra em nenhum. Decisão do Guilherme de 2026-11-14 ("o mais barato", docs/decisoes.md).
# Limite registrado: parêntese que começa com comando passa sem pergunta (& (Get-Command git) status,
# & (Join-Path $d 'git.exe') status).
CALL_AMP='(^|[^&>])&[[:space:]]*'
CALL_DOT=$'(^|[;|{(&\n])[[:space:]]*\\.[[:space:]]*'
RE_CALL_QUOTED="${CALL_AMP}\([[:space:]]*QSTR[0-9]+|${CALL_DOT}\([[:space:]]*QSTR[0-9]+"
RE_CALL_VAR="${CALL_AMP}\(?[[:space:]]*\\\$|${CALL_DOT}\(?[[:space:]]*\\\$"
RE_CALL_QSTR="(${CALL_AMP}|${CALL_DOT})QSTR([0-9]+)"
MSG_CALL_VAR="Pode rodar? Programa vindo de variável depois de & ou . (o hook não sabe o que vai rodar)."
check_call_quoted_var() {   # & "$git", . "$script": o nome final do texto entre aspas tem $
  local rest="$LIST_CTX" n nm m
  while [[ "$rest" =~ $RE_CALL_QSTR ]]; do
    m="${BASH_REMATCH[0]}"; n="${BASH_REMATCH[${#BASH_REMATCH[@]}-1]}"
    nm="${QS[10#$n]-}"; nm="${nm##*[\\/]}"
    if [[ "$nm" == *'$'* ]]; then ask "$MSG_CALL_VAR"; fi
    rest="${rest#*"$m"}"
  done
  return 0
}

# ---------- análise de um comando completo (recursiva) ----------
analyze() {
  local text="$1" depth="${2:-0}"
  (( depth > 4 )) && deny "comando aninhado demais para conferir"
  if (( FW_STOP )); then return 0; fi   # a passada nova parou no teto das chaves (ver o fw_brace_text abaixo)
  [[ "$text" == *"$PIPE_MARK"* || "$text" == *"$FMARK"* || "$text" == *"$BR_OPEN"* || "$text" == *"$BR_CLOSE"* \
     || "$text" == *"$VSTART"* || "$text" == *"$VEND"* ]] && deny "caractere de controle no comando (a marca interna do pipe)"
  # Cada nível começa na primeira passada e com o seu pipe.
  local ALIAS_MODE=0 RW_MODE=0 ENV_PRECISE=0
  local PIPE_IN=0; local -a PIPE_PREV=()
  local saved_qs=("${QS[@]+"${QS[@]}"}") saved_qt=("${QT[@]+"${QT[@]}"}")
  local p_clear="$SEG_CLEAR" p_unset="$SEG_UNSET" p_set="$SEG_SET"   # o env de fora vale aqui dentro
  local -A bv_exp=() bv_pre=(); bash_view_enter
  QS=(); QT=()
  if (( FAITHFUL )) && [[ "$SHELL_CTX" != cmd ]]; then
    # a leitura fiel: as linhas continuadas saem na leitura das aspas (fw_strip_quotes), como o shell do nível as junta
    fw_strip_heredocs "$text"; text="$REPLY"
  else
    join_continuations "$text"; text="$REPLY"
    strip_heredocs "$text"; text="$REPLY"
  fi
  if (( FAITHFUL )) && [[ "$SHELL_CTX" == bash && ( "$text" == *"@'"* || "$text" == *'@"'* ) ]]; then
    # No bash, o @'…'@ do PowerShell são aspas comuns; a regra pelo nome o deixa de fora como a main (limite registrado)
    ps_herestring_strip "$text"; check_guard_names "$REPLY"
  else
    check_guard_names "$text"
  fi
  if [[ "$text" == *" HEREDOC "* || "$text" == *" HERESTRING"* ]]; then HEREDOC_SEEN=1; fi
  if [[ "$text" == *" HEREDOC_SUBST "* ]]; then
    deny "heredoc sem aspas no marcador (ou here-string @\"...\"@) com \$(...) ou crase no corpo: isso executa e não é conferido; use <<'FIM' ou @'...'@"
  fi
  STRIPPED=""
  if (( FAITHFUL )) && [[ "$SHELL_CTX" != cmd ]]; then FW_NEST=0; fw_strip_quotes "$text"; else strip_quotes "$text"; fi
  local s="$STRIPPED"
  local LIST_CTX="$STRIPPED"   # para o quoted_list do check_segment (escopo dinâmico; cada nível tem o seu)
  # O corte no "(" separa o programa dos argumentos: & ("git") push e . ("git") push rodavam o git sem
  # conferência, e & $x roda o que estiver na variável. Olha o texto sem aspas inteiro, antes do corte.
  if [[ "$LIST_CTX" =~ $RE_CALL_QUOTED ]]; then deny "programa entre parênteses depois de & ou . (escreva o nome do programa direto)"; fi
  if [[ "$LIST_CTX" =~ $RE_CALL_VAR ]]; then ask "$MSG_CALL_VAR"; fi
  check_call_quoted_var
  # Na leitura fiel, o ; o | e o & escapados (\; \| \&) são texto para o bash, não separadores
  if (( FAITHFUL )); then s="${s//\\;/\\_}"; s="${s//\\|/\\_}"; s="${s//\\&/\\_}"; fi
  s="${s//>|/>}"            # >| é um > (sobrescreve com noclobber); sem isso o | cortava o alvo
  s="${s//&&/$'\n'}"; s="${s//||/$'\n'}"
  s="${s//|/$'\n'"$PIPE_MARK "}";  s="${s//;/$'\n'}"   # o pipe marca o comando seguinte
  if (( FAITHFUL )); then
    faithful_rewrite "$s"; protect_placeholders "$REPLY"; s="$REPLY"
    # furos 5, item 5: a variante com o ${…} e o $(…) inteiros (fora do cmd, que fica com a leitura da main)
    if [[ "$SHELL_CTX" != cmd ]]; then fw_variants "$s"; s="$REPLY"; fi
  else
    cut_assign_subst "$s"; s="$REPLY"
  fi
  s="${s//(/$'\n'}";  s="${s//)/$'\n'}"
  # a expansão de chaves do bash, palavra por palavra, antes do corte no { e no }
  if (( FAITHFUL )) && [[ "$SHELL_CTX" == bash ]]; then
    fw_brace_text "$s"; s="$REPLY"
    # Passou do teto: a pergunta já está garantida, e a leitura da main e a passada fiel antiga leem o comando todo.
    # A passada nova para aqui (FW_STOP), para o tempo não crescer com o tamanho do comando (revisão do 31be275).
    if (( BRACE_BIG )); then FW_STOP=1; s=""; SUBS=(); fi
  fi
  s="${s//\{\}/ BRACES }"   # o {} do xargs -I {} e do find -exec é argumento, não bloco
  s="${s//\{/$'\n'}"; s="${s//\}/$'\n'}"
  if (( FAITHFUL )); then s="${s//$BR_OPEN/\{}"; s="${s//$BR_CLOSE/\}}"; fi
  local seg
  # O PowerShell roda o que vem colado ou logo depois de um bloco vazio (if (1) {}git push ...):
  # o que vem depois de cada {} também é conferido como segmento próprio.
  if [[ "$s" == *" BRACES "* ]]; then
    local extra="" ln rest xin=0
    while IFS= read -r ln; do
      # a variante (furos 5) não manda linhas para fora do bloco dela: as da linha de sempre já vêm abaixo
      if [[ "$ln" == "$VSTART" ]]; then xin=1; continue; elif [[ "$ln" == "$VEND" ]]; then xin=0; continue; fi
      (( xin )) && continue
      rest="$ln"
      while [[ "$rest" == *" BRACES "* ]]; do rest="${rest#*" BRACES "}"; extra+=$'\n'"$rest"; done
    done <<<"$s"
    s+="$extra"
  fi
  # 1ª passada.
  # a) As variáveis das travas (PITWALL_ALLOW_PUSH, GIT_CONFIG_COUNT/KEY_<n>/PARAMETERS): NOME= ou
  #    $env:NOME seguido de =, em QUALQUER posição fora das aspas, é negado. É o lado fechado: um
  #    grep -n PITWALL_ALLOW_PUSH=1 sem aspas também cai aqui (com aspas, passa).
  # b) As outras: só as atribuições antes do programa (valem para o comando inteiro); depois do
  #    programa, NOME=valor é argumento. As do env são lidas no strip_runners.
  # As linhas da variante (entre VSTART e VEND, furos 5) não entram aqui: a linha de sempre já trouxe as atribuições.
  local invar=0
  while IFS= read -r seg; do
    if [[ "$seg" == "$VSTART" ]]; then invar=1; continue; elif [[ "$seg" == "$VEND" ]]; then invar=0; continue; fi
    (( invar )) && continue
    local -a tk=(); read -r -a tk <<<"$seg" || true
    (( ${#tk[@]} == 0 )) && continue
    local j name val
    for (( j=0; j<${#tk[@]}; j++ )); do
      name=""
      # env: + variável das travas em qualquer lugar do token, sem olhar o operador: $env:X += 1,
      # ${env:X} = 1 (as chaves já cortaram o token), ($env:X = 1)...
      if [[ "${tk[j]^^}" =~ $RE_ENV_GUARD ]]; then check_guard_var "${BASH_REMATCH[1]}"; fi
      if [[ "${tk[j]}" =~ $RE_ANY_ASSIGN ]]; then name="${BASH_REMATCH[2]}"
      elif [[ "${tk[j]}" =~ $RE_PS_ENV && "${tk[j+1]-}" == "=" ]]; then name="${BASH_REMATCH[1]}"; fi
      if [[ -n "$name" ]]; then check_guard_var "$name"; fi
    done
    for (( j=0; j<${#tk[@]}; j++ )); do
      name=""; val=""
      case "${tk[j]}" in export|local|declare|typeset|readonly|set|-x|-g|"&"|"$PIPE_MARK"|"$FMARK") continue;; esac
      if [[ "${tk[j]}" =~ $RE_PS_ENV_ASSIGN || "${tk[j]}" =~ $RE_ENV_ASSIGN ]]; then
        name="${BASH_REMATCH[1]}"; val="${BASH_REMATCH[2]}"
        if [[ -z "$val" && "${tk[j+1]-}" =~ ^QSTR[0-9]+$ ]]; then val="${tk[j+1]}"; (( j++ )) || true; fi
      elif [[ "${tk[j]}" =~ $RE_PS_ENV && "${tk[j+1]-}" == "=" ]]; then
        name="${BASH_REMATCH[1]}"; val="${tk[j+2]-}"; (( j+=2 ))
      else
        break   # chegou ao programa
      fi
      expand_inline "$val"; ENVV[$name]="$REPLY"
    done
    if (( ! ALIAS_BT )); then bash_assign_scan "${tk[@]}"; fi
  done <<<"$s"
  # A chave do .githooks/pre-push é do Guilherme, no terminal dele (nunca um agente).
  local k
  for k in "${!ENVV[@]}"; do
    if [[ "${k^^}" == PITWALL_ALLOW_PUSH ]]; then deny "PITWALL_ALLOW_PUSH é só do Guilherme, no terminal dele"; fi
  done
  # 2ª passada: os programas. O comando que recebe um pipe leva o anterior (PIPE_PREV, o lado esquerdo);
  # sem nada na linha da marca (echo x |, quebra de linha, bash; ou | (bash)), a marca passa para o
  # comando seguinte. O lado esquerdo que termina em ) ou } chega vazio e não é literal.
  # A FMARK (só na passada F) recebe o mesmo lado esquerdo da última marca do pipe (stage_src).
  local -a prev_a=() pend_prev=() stage_src=(); local pend=0
  local -A pre=()
  # O bloco da variante (furos 5): o estado, o pipe e os contadores das chaves (um bash -c dentro dela expande as
  # chaves dele) voltam ao que eram no fim dele (VEND); ela só nega ou pergunta
  local sv_eb sv_cwd sv_hd sv_clear sv_unset sv_set; local -A sv_envv=(); local -a sv_subs=()
  local -a vp_prev=() vp_pp=() vp_ss=(); local vp_pend=0 vb_w vb_c vb_o vb_b vb_s
  while IFS= read -r seg; do
    if [[ "$seg" == "$VSTART" ]]; then
      state_save; vp_prev=("${prev_a[@]+"${prev_a[@]}"}"); vp_pp=("${pend_prev[@]+"${pend_prev[@]}"}"); vp_ss=("${stage_src[@]+"${stage_src[@]}"}"); vp_pend=$pend
      vb_w=$BRACE_WORDS; vb_c=$BRACE_CHARS; vb_o=$BRACE_OPENS; vb_b=$BRACE_BIG; vb_s=$FW_STOP
      prev_a=(); pend_prev=(); stage_src=(); pend=0; continue
    elif [[ "$seg" == "$VEND" ]]; then
      state_restore; prev_a=("${vp_prev[@]+"${vp_prev[@]}"}"); pend_prev=("${vp_pp[@]+"${vp_pp[@]}"}"); stage_src=("${vp_ss[@]+"${vp_ss[@]}"}"); pend=$vp_pend
      BRACE_WORDS=$vb_w; BRACE_CHARS=$vb_c; BRACE_OPENS=$vb_o; BRACE_BIG=$vb_b; FW_STOP=$vb_s
      continue
    fi
    local -a tk=(); read -r -a tk <<<"$seg" || true
    if [[ "${tk[0]-}" == "$PIPE_MARK" ]]; then
      pend=1; pend_prev=("${prev_a[@]+"${prev_a[@]}"}"); stage_src=("${pend_prev[@]+"${pend_prev[@]}"}"); tk=("${tk[@]:1}")
    elif [[ "${tk[0]-}" == "$FMARK" ]]; then
      pend=1; pend_prev=("${stage_src[@]+"${stage_src[@]}"}"); tk=("${tk[@]:1}")
    fi
    local -a a=() ; local t skipval=0 rnext="" saw_kw=0
    pre=(); SEG_STDIN=""
    for t in "${tk[@]+"${tk[@]}"}"; do
      if [[ -n "$rnext" ]]; then check_redirect "$rnext" "$t"; rnext=""; continue; fi
      if [[ "$t" =~ $RE_REDIR ]]; then
        split_redirect "$t"
        if [[ -n "$REPLY" ]]; then a+=("$REPLY"); fi
        if [[ -z "$REDIR_TGT" ]]; then rnext="$REDIR_OP"; else check_redirect "$REDIR_OP" "$REDIR_TGT"; fi
        continue
      fi
      if (( skipval )); then skipval=0; [[ "$t" =~ ^QSTR[0-9]+$ ]] && continue; fi
      # O & solto sai em qualquer posição (e o . só no começo). Parece erro de precedência, mas é o que
      # deixa o env & git push e o nohup & git push serem lidos como env git push e negados: tirar o &
      # só no começo os deixava passar (testado em 2026-11-15). Fica como está.
      [[ "$t" == "&" || "$t" == "." && ${#a[@]} -eq 0 ]] && continue
      if (( ${#a[@]} == 0 )) && [[ "$t" == "export" || "$t" == "local" || "$t" == "declare" || "$t" =~ ^\$?[A-Za-z_][A-Za-z0-9_:]*(\[[^]]*\])?\+?= || "$t" =~ ^\$[Ee][Nn][Vv]: || "$t" == "=" ]]; then
        [[ "$t" == *= || "$t" == "=" ]] && skipval=1
        # A visão do bash: X=v antes do programa chega só a este comando (SEG_PRE)
        if [[ "$t" == export || "$t" == local || "$t" == declare ]]; then saw_kw=1
        elif (( ! saw_kw )) && [[ "$t" =~ ^([A-Za-z_][A-Za-z0-9_]*)=(.*)$ ]]; then
          local pn="${BASH_REMATCH[1]}"; expand_inline "${BASH_REMATCH[2]}"; pre[$pn]="$REPLY"
        fi
        continue
      fi
      a+=("$t")
    done
    prev_a=("${a[@]+"${a[@]}"}")
    (( ${#a[@]} == 0 )) && continue
    PIPE_IN="$pend"; PIPE_PREV=("${pend_prev[@]+"${pend_prev[@]}"}"); pend=0; pend_prev=()
    SEG_CLEAR="$p_clear"; SEG_UNSET="$p_unset"; SEG_SET="$p_set"
    SEG_PRE=(); for t in "${!pre[@]}"; do SEG_PRE[$t]="${pre[$t]}"; done
    check_segment "$depth" "${a[@]}"
  done <<<"$s"
  SEG_CLEAR="$p_clear"; SEG_UNSET="$p_unset"; SEG_SET="$p_set"
  bash_view_leave
  QS=("${saved_qs[@]+"${saved_qs[@]}"}"); QT=("${saved_qt[@]+"${saved_qt[@]}"}")
  # o que estava dentro de "$( ... )"
  local -a subs=("${SUBS[@]+"${SUBS[@]}"}"); SUBS=()
  local sb; for sb in "${subs[@]+"${subs[@]}"}"; do analyze "$sb" $((depth+1)); done
}

# ---------- programas que só executam o seguinte ----------
# env, command, nohup, time, timeout, stdbuf, winpty, exec, nice e xargs: o comando conferido é o que vem depois, como se
# fosse o primeiro. As atribuições do env entram no ENVV; o -i e o -u X vão para o SEG_*.
# Mexe no "a" de quem chama (check_segment). RUNNER_DONE=1: não sobrou nada para conferir.
RE_ENV_ASSIGN='^([A-Za-z_][A-Za-z0-9_]*)=(.*)$'
RE_CLAUDE_DIR='(^|[\\/])\.(claude|githooks)[\\/]*$'
RUNNER_DONE=0; XARGS_SEEN=0; ENV_CHDIR=""
# Furos 5, item 6: as opções do env como o env do coreutils as lê (só na passada a mais, ENV_PRECISE=1). As letras de um
# grupo valem uma a uma (-vC <pasta> é -v e -C <pasta>; -iu X, -0C <pasta>, -iS "…"); o u, o C, o S e o a levam o resto
# do grupo ou o próximo argumento (-a x git commit roda o git com o nome x). Mexe no "a" de quem chama.
env_precise() {   # $1 = profundidade
  local depth="$1" o k ch val
  while (( ${#a[@]} > 0 )); do
    expand_inline "${a[0]}"; o="$REPLY"
    case "$o" in
      --) a=("${a[@]:1}"); return 0;;
      --ignore-environment|-) SEG_CLEAR=1; a=("${a[@]:1}");;
      --unset=*) SEG_UNSET+="${o#--unset=} "; a=("${a[@]:1}");;
      --chdir=*) ENV_CHDIR="${o#--chdir=}"; a=("${a[@]:1}");;
      --argv0=*) a=("${a[@]:1}");;
      --split-string=*) val="${o#--split-string=}"; a=("${a[@]:1}"); expand_inline "${a[*]+"${a[*]}"}"; analyze "$val $REPLY" $((depth+1)); RUNNER_DONE=1; return 0;;
      --unset|--chdir|--argv0|--split-string)
        expand_inline "${a[1]-}"; val="$REPLY"
        case "$o" in
          --unset) SEG_UNSET+="$val ";;
          --chdir) ENV_CHDIR="$val";;
          --split-string) expand "${a[1]-}"; val="$REPLY"; a=("${a[@]:2}"); expand_inline "${a[*]+"${a[*]}"}"; analyze "$val $REPLY" $((depth+1)); RUNNER_DONE=1; return 0;;
        esac
        a=("${a[@]:2}");;
      --*) a=("${a[@]:1}");;
      -?*)
        a=("${a[@]:1}")
        for (( k=1; k<${#o}; k++ )); do
          ch="${o:k:1}"
          case "$ch" in
            i) SEG_CLEAR=1;;
            u|C|S|a)
              if (( k+1 < ${#o} )); then val="${o:k+1}"; else expand_inline "${a[0]-}"; val="$REPLY"; [[ "$ch" == S ]] && { expand "${a[0]-}"; val="$REPLY"; }; a=("${a[@]:1}"); fi
              case "$ch" in
                u) SEG_UNSET+="$val ";;
                C) ENV_CHDIR="$val";;
                S) expand_inline "${a[*]+"${a[*]}"}"; analyze "$val $REPLY" $((depth+1)); RUNNER_DONE=1; return 0;;
              esac
              break;;
          esac
        done;;
      *) return 0;;
    esac
  done
  return 0
}
strip_runners() {
  local depth="$1" p o n v
  RUNNER_DONE=0; XARGS_SEEN=0; ENV_CHDIR=""
  while (( ${#a[@]} > 0 )); do
    prog_name "${a[0]}"; p="$REPLY"
    case "$p" in
      # Furos 5, item 1: as palavras reservadas do bash que vêm antes de um comando (if git push …; then git push …;
      # for …; do git push …; ! git push …; coproc git push …). A leitura de sempre fica como a da main (o programa é
      # a palavra, e nada é conferido); a passada a mais (RW_MODE=1, com o estado guardado; só nega) tira a palavra e as
      # atribuições logo depois dela e confere o comando. O time já é tirado acima; o { e o } já cortam. O builtin
      # entra junto (builtin cd <a main> && git commit, item 2).
      if|then|elif|else|do|while|until|'!'|coproc|builtin)
        # no PowerShell (conferido no analisador do 5.1 em 18/11), ! git push … e for …; do …; done são erro de análise, e
        # nada roda: lá a passada a mais não vale (sem o campo da ferramenta, vale, o lado fechado)
        if [[ "$SHELL_CTX" == ps && ( "$TOOL" == Bash || "$TOOL" == PowerShell ) ]]; then return 0; fi
        if (( ! RW_MODE )); then RW_HIT=1; return 0; fi
        a=("${a[@]:1}")
        while (( ${#a[@]} > 0 )) && [[ "${a[0]}" =~ $RE_ENV_ASSIGN ]]; do
          n="${BASH_REMATCH[1]}"; expand_inline "${BASH_REMATCH[2]}"
          if (( ! ALIAS_MODE )); then ENVV[$n]="$REPLY"; SEG_SET+="$n "; fi
          a=("${a[@]:1}")
        done;;
      env)
        a=("${a[@]:1}")
        if (( ENV_PRECISE )); then
          env_precise "$depth"; (( RUNNER_DONE )) && return 0
        else
        while (( ${#a[@]} > 0 )); do
          expand_inline "${a[0]}"; o="$REPLY"
          # furos 5, item 6: as opções agrupadas (-vC, -iu, -iS, -0C) e o -a (--argv0) leem diferente na leitura certa;
          # a de sempre fica como a da main, e a certa roda a mais (ENV_PRECISE=1; só nega)
          if [[ "$o" == -a || "$o" == --argv0 || "$o" =~ ^-[^-uCS]. ]] && (( ! ENV_PRECISE )); then ENV2_HIT=1; fi
          case "$o" in
            -i|--ignore-environment|-) SEG_CLEAR=1; a=("${a[@]:1}");;
            -u|--unset) expand_inline "${a[1]-}"; SEG_UNSET+="$REPLY "; a=("${a[@]:2}");;
            --unset=*) SEG_UNSET+="${o#--unset=} "; a=("${a[@]:1}");;
            -u?*) SEG_UNSET+="${o#-u} "; a=("${a[@]:1}");;
            # env -C <pasta>: o programa roda nessa pasta; o check_git confere também a branch dela (ENV_CHDIR)
            -C|--chdir) expand_inline "${a[1]-}"; ENV_CHDIR="$REPLY"; a=("${a[@]:2}");;
            --chdir=*) ENV_CHDIR="${o#--chdir=}"; a=("${a[@]:1}");;
            -C?*) ENV_CHDIR="${o#-C}"; a=("${a[@]:1}");;
            -S|--split-string|-S?*|--split-string=*)
              # env -S "git push ...": a string é o comando
              if [[ "$o" == -S || "$o" == --split-string ]]; then expand "${a[1]-}"; v="$REPLY"; a=("${a[@]:2}")
              else v="${o#--split-string=}"; v="${v#-S}"; a=("${a[@]:1}"); fi
              expand_inline "${a[*]+"${a[*]}"}"; analyze "$v $REPLY" $((depth+1)); RUNNER_DONE=1; return 0;;
            --) a=("${a[@]:1}"); break;;
            -*) a=("${a[@]:1}");;
            *) break;;
          esac
        done
        fi
        while (( ${#a[@]} > 0 )) && [[ "${a[0]}" =~ $RE_ENV_ASSIGN ]]; do
          n="${BASH_REMATCH[1]}"; expand_inline "${BASH_REMATCH[2]}"; v="$REPLY"
          if [[ "${n^^}" == PITWALL_ALLOW_PUSH ]]; then deny "PITWALL_ALLOW_PUSH é só do Guilherme, no terminal dele"; fi
          # Na segunda passada (env.cmd), as variáveis não valem: o roteiro pode não defini-las.
          if (( ! ALIAS_MODE )); then ENVV[$n]="$v"; SEG_SET+="$n "; fi
          a=("${a[@]:1}")
        done;;
      command)
        a=("${a[@]:1}")
        while (( ${#a[@]} > 0 )) && [[ "${a[0]}" == -* ]]; do
          # command -v/-V só diz onde está o programa; não executa nada (o command.cmd -v, sim)
          if [[ "${a[0]}" == *[vV]* ]] && (( ! ALIAS_MODE )); then RUNNER_DONE=1; return 0; fi
          a=("${a[@]:1}")
        done;;
      nohup|time)
        a=("${a[@]:1}")
        while (( ${#a[@]} > 0 )) && [[ "${a[0]}" == -p || "${a[0]}" == -- ]]; do a=("${a[@]:1}"); done;;
      exec)
        a=("${a[@]:1}")
        while (( ${#a[@]} > 0 )); do
          case "${a[0]}" in -a) a=("${a[@]:2}");; --) a=("${a[@]:1}"); break;; -*) a=("${a[@]:1}");; *) break;; esac
        done;;
      timeout)
        # timeout [opções] DURAÇÃO comando. O que começa com / é o timeout /t do Windows, que não
        # executa nada: fica como está. No resto, um token sai sempre como duração (1e3, inf, 0x10,
        # +5... valem para o coreutils, e conferir o formato deixava o comando passar).
        local -a before=("${a[@]}")
        a=("${a[@]:1}")
        while (( ${#a[@]} > 0 )); do
          case "${a[0]}" in
            -s|-k|--signal|--kill-after) a=("${a[@]:2}");;
            -s?*|-k?*|--signal=*|--kill-after=*|--foreground|--preserve-status|-v|--verbose) a=("${a[@]:1}");;
            --) a=("${a[@]:1}"); break;;
            *) break;;
          esac
        done
        if (( ${#a[@]} > 0 )) && [[ "${a[0]}" == /* ]] && (( ! ALIAS_MODE )); then a=("${before[@]}"); return 0; fi
        if (( ${#a[@]} > 0 )); then a=("${a[@]:1}"); fi;;
      stdbuf)
        a=("${a[@]:1}")
        while (( ${#a[@]} > 0 )); do
          case "${a[0]}" in
            -i|-o|-e|--input|--output|--error) a=("${a[@]:2}");;
            -i?*|-o?*|-e?*|--input=*|--output=*|--error=*) a=("${a[@]:1}");;
            --) a=("${a[@]:1}"); break;;
            *) break;;
          esac
        done;;
      winpty)
        a=("${a[@]:1}")
        while (( ${#a[@]} > 0 )) && [[ "${a[0]}" == -* ]]; do a=("${a[@]:1}"); done;;
      nice)
        a=("${a[@]:1}")
        while (( ${#a[@]} > 0 )); do
          case "${a[0]}" in -n|--adjustment) a=("${a[@]:2}");; --) a=("${a[@]:1}"); break;; -*) a=("${a[@]:1}");; *) break;; esac
        done;;
      xargs)
        # o comando é o argumento; o resto dos argumentos vem da entrada e não dá para ver
        a=("${a[@]:1}")
        while (( ${#a[@]} > 0 )); do
          case "${a[0]}" in
            -I|-L|-n|-P|-s|-d|-E|-a|--max-args|--max-lines|--max-procs|--max-chars|--delimiter|--arg-file|--eof|--replace|--process-slot-var) a=("${a[@]:2}");;
            --) a=("${a[@]:1}"); break;;
            -*) a=("${a[@]:1}");;
            *) break;;
          esac
        done
        XARGS_SEEN=1;;
      *) return 0;;
    esac
  done
  return 0
}

# Com heredoc ou here-string no comando, todo interpretador é negado; a única exceção é rodar um
# arquivo de roteiro (bash x.sh, python x.py, powershell -File x.ps1, o .ps1 implícito) que não seja
# a entrada (-, /dev/stdin, /dev/fd/0, /proc/self/fd/0). -c, -e, -Command, iex e wsl são negados.
RE_STDIN_PATH='^(-|/dev/stdin|/dev/fd/0|/proc/self/fd/0)$'

# Opções do powershell e do pwsh pelo prefixo, como o próprio PowerShell as lê: vale se o nome inteiro
# começa com o que foi escrito e o escrito tem pelo menos o mínimo (-exec e -Exec são -ExecutionPolicy,
# -WindowS é -WindowStyle, -co é -Command). Sem isso, -exec bypass caía no "-*", e o bypass virava o
# comando implícito. REPLY = command|file|enc|val (leva um valor)|sw (o resto, sem valor). O -Command vem
# antes, para o prefixo em dúvida ser conferido como comando. Com ":" (-ExecutionPolicy:Bypass) o
# valor vem colado e o token fica sozinho (o -File:caminho e o -Command:x são limite registrado).
# Mínimos desconhecidos ficam altos: a opção não reconhecida não leva valor, e o token seguinte é conferido.
# $2 = o programa (powershell ou pwsh): -WorkingDirectory/-wd, -SettingsFile, -ConfigurationFile,
# -CustomPipeName e -EncodedArguments/-ea só existem no pwsh; no powershell 5.1 eles não levam valor, e o
# token seguinte é conferido (powershell -wo "x; git push" passava). No pwsh, -in é -Interactive: o
# -InputFormat só começa em -inp (pwsh -in -enc X passava).
PS_N=""
ps_pfx() { [[ "$1" == "$PS_N"* && ${#PS_N} -ge $2 ]]; }
ps_opt_kind() {
  PS_N="${1,,}"; PS_N="${PS_N#-}"; REPLY=sw
  [[ -z "$PS_N" || "$PS_N" == *:* ]] && return 0
  if ps_pfx command 1; then REPLY=command
  elif ps_pfx file 1; then REPLY=file
  elif ps_pfx encodedcommand 1 || [[ "$PS_N" == ec ]]; then REPLY=enc
  elif ps_pfx executionpolicy 2 || [[ "$PS_N" == ep ]] \
    || ps_pfx windowstyle 1 || ps_pfx version 1 \
    || ps_pfx inputformat 3 || [[ "$PS_N" == if ]] \
    || ps_pfx outputformat 1 || [[ "$PS_N" == of ]] \
    || ps_pfx configurationname 6 || ps_pfx psconsolefile 13; then REPLY=val
  elif [[ "${2-}" == pwsh ]] && {
      ps_pfx workingdirectory 2 || [[ "$PS_N" == wd ]] \
      || ps_pfx settingsfile 8 || ps_pfx configurationfile 17 || ps_pfx custompipename 14 \
      || ps_pfx encodedarguments 8 || [[ "$PS_N" == ea ]]; }; then REPLY=val
  fi
  return 0
}
is_interpreter() {
  case "$1" in bash|sh|zsh|dash|ksh|powershell|pwsh|cmd|iex|invoke-expression|python|python3|py|node|perl|ruby|wsl|source) return 0;; esac
  return 1
}
script_ok() {   # $1 = argumento; 0 = é um arquivo de roteiro (não a entrada, nem marcador, nem variável)
  expand "$1"; local f="$REPLY"
  [[ -z "$f" || "$f" =~ $RE_STDIN_PATH || "$f" == HEREDOC || "$f" == HERESTRING || "$f" == BRACES || "$f" == *'$'* ]] && return 1
  return 0
}
runs_script_file() {   # $1 = programa, $2.. = argumentos. 0 = roda um arquivo de roteiro
  local p="$1"; shift
  local -a v=("$@"); local i=0 o
  case "$p" in
    bash|sh|zsh|dash|ksh|source|python|python3|py|node|perl|ruby)
      while (( i < ${#v[@]} )); do
        o="${v[i]}"
        case "$o" in
          --) (( i++ )) || true; break;;
          -o|-O|--rcfile|--init-file) (( i+=2 )); continue;;
          --*) (( i++ )) || true; continue;;
          -*) if [[ "$o" =~ [cesmE] ]]; then return 1; fi; (( i++ )) || true; continue;;   # -c, -e, -s, -m: código ou entrada
        esac
        break
      done
      if (( i < ${#v[@]} )) && script_ok "${v[i]}"; then return 0; fi
      return 1;;
    powershell|pwsh)
      while (( i < ${#v[@]} )); do
        o="${v[i]}"
        if [[ "$o" == -* ]]; then
          [[ "$o" == - ]] && return 1
          ps_opt_kind "$o" "$p"
          case "$REPLY" in
            file) if script_ok "${v[i+1]-}"; then return 0; fi; return 1;;
            command|enc) return 1;;
            val) (( i+=2 )); continue;;
            *) (( i++ )) || true; continue;;
          esac
        fi
        expand "${v[i]}"
        if [[ "${REPLY,,}" == *.ps1 ]] && script_ok "${v[i]}"; then return 0; fi
        return 1                                # o comando implícito
      done
      return 1;;
  esac
  return 1                                      # cmd, iex, Invoke-Expression, wsl
}

# ---------- pipe para um interpretador que lê a entrada ----------
# O que chega pelo pipe a um interpretador sem comando nem roteiro é executado: echo "git push" | bash,
# | sh -s, | powershell -, | powershell -Command -, | pwsh -nop -, | cmd (sem /c), | iex, | . /dev/stdin.
# O texto literal do comando à esquerda é conferido como comando; o que não é literal pergunta.
# Limites registrados (nota de 2026-11-15): python/node/perl/ruby e wsl lendo a entrada, e o xargs bash.
# A marca é um caractere de controle (0x02), que não chega no comando: o JSON não traz caractere de controle
# cru, e a leitura do JSON não decodifica \u. Um texto comum (o __PITWALL_PIPE__ da primeira versão) podia ser
# escrito no comando e era pulado na leitura das atribuições. Mesmo assim, o analyze nega o comando que já
# traga a marca.
PIPE_MARK=$'\x02'
pipe_reads_stdin() {   # $1 = programa, $2 = o primeiro token expandido, $3.. = argumentos; 0 = lê a entrada
  local p="$1" r0="$2"; shift 2
  local -a v=("$@"); local i=0 o
  [[ "$r0" =~ $RE_STDIN_PATH ]] && return 0      # . /dev/stdin (o . sai antes)
  case "$p" in
    bash|sh|zsh|dash|ksh)
      while (( i < ${#v[@]} )); do
        expand "${v[i]}"; o="$REPLY"
        case "$o" in
          -|--) (( i++ )) || true; break;;
          -o|-O|+o|+O|--rcfile|--init-file) (( i+=2 )); continue;;
          --*) (( i++ )) || true; continue;;
          -*|+*)
            [[ "$o" == -*c* ]] && return 1        # -c: o texto do argumento (conferido no check_segment)
            [[ "$o" == -*s* ]] && return 0        # -s: a entrada, com argumentos
            (( i++ )) || true; continue;;
        esac
        break
      done
      (( i >= ${#v[@]} )) && return 0
      expand "${v[i]}"; [[ "$REPLY" =~ $RE_STDIN_PATH ]] && return 0
      return 1;;
    source)
      expand "${v[0]-}"; [[ "$REPLY" =~ $RE_STDIN_PATH ]] && return 0
      return 1;;
    powershell|pwsh)
      while (( i < ${#v[@]} )); do
        expand "${v[i]}"; o="$REPLY"
        [[ "$o" == - ]] && return 0
        if [[ "$o" == -* ]]; then
          ps_opt_kind "$o" "$p"
          case "$REPLY" in
            command|file) expand "${v[i+1]-}"; [[ "$REPLY" == - ]] && return 0; return 1;;
            enc) return 1;;
            val) (( i+=2 )); continue;;
            *) (( i++ )) || true; continue;;
          esac
        fi
        return 1                                  # o comando implícito ou o roteiro
      done
      return 0;;                                  # sem comando: lê a entrada
    cmd)
      for o in "${v[@]+"${v[@]}"}"; do expand "$o"; [[ "${REPLY,,}" == /c ]] && return 1; done
      return 0;;                                  # sem /c (também /k): lê a entrada
    iex|invoke-expression)
      (( ${#v[@]} == 0 )) && return 0
      return 1;;
  esac
  return 1
}
pipe_left() {   # $@ = o comando à esquerda do pipe; REPLY = "=texto" (literal) ou "?" (não dá para conferir)
  if pipe_left_text "$@"; then REPLY="=$PL_TEXT"; else REPLY="?"; fi
  return 0
}
PL_TEXT=""
pipe_left_text() {   # 0 = literal (PL_TEXT = o texto); 1 = não dá para conferir
  PL_TEXT=""
  (( $# == 0 )) && return 1                       # o lado esquerdo termina em ) ou }
  local -a v=("$@") w=(); local p t x sp="" nl=""
  prog_raw "${v[0]}"; p="$REPLY"
  if (( $# == 1 )) && [[ "${v[0]}" =~ ^QSTR[0-9]+(,QSTR[0-9]+)*$ ]]; then
    IFS=, read -r -a w <<<"${v[0]}" || true       # um texto entre aspas sozinho, ou uma lista (PowerShell)
  else
    case "$p" in
      echo|write-output|write|write-host)
        w=("${v[@]:1}")
        while (( ${#w[@]} > 0 )) && [[ "${w[0]}" =~ ^-[A-Za-z]+$ ]]; do w=("${w[@]:1}"); done;;
      printf)
        (( $# == 2 )) || return 1
        expand "${v[1]}"; [[ "$REPLY" == -* || "$REPLY" == *%* ]] && return 1
        w=("${v[1]}");;
      *) return 1;;                               # cat arquivo, Get-Content, outro comando
    esac
  fi
  for t in "${w[@]+"${w[@]}"}"; do
    [[ "$t" == HEREDOC || "$t" == HERESTRING || "$t" == BRACES ]] && return 1
    expand_inline "$t"; x="$REPLY"
    [[ "$x" == *'$'* ]] && return 1   # variável ou $(...): o texto muda
    # a crase também muda o texto, fora num texto entre aspas lido pelo PowerShell na leitura fiel: lá a crase que
    # sobra já é literal ("echo ``git push …``" | bash entrega a crase ao bash)
    if [[ "$x" == *'`'* ]] && ! { (( FAITHFUL )) && [[ "$SHELL_CTX" == ps && "$t" =~ ^QSTR[0-9]+$ ]]; }; then return 1; fi
    sp+="${sp:+ }$x"; nl+="$x"$'\n'
  done
  # Os dois jeitos: o echo do bash junta com espaço, o Write-Output do PowerShell põe um por linha.
  t="$sp"$'\n'"$nl"; t="${t//\\n/$'\n'}"; t="${t//\\r/}"; t="${t//\\t/ }"
  PL_TEXT="$t"
  # Sobrou uma \ (printf 'git push origin \053main', echo -e '\x2b', \+main): o interpretador pode ler outro texto.
  # O texto continua conferido como está, e o comando também pergunta.
  PL_ESC=0; [[ "$t" == *\\* ]] && PL_ESC=1
  return 0
}
PL_ESC=0

# ---------- o estado que uma conferência a mais pode mexer ----------
# A segunda passada e o texto do pipe são conferidos como comando, mas o que eles definem não vale para o
# resto: um "git switch -c x" ou um "cd" ali deixaria um git commit ou um dotnet run seguinte passar. As
# variáveis sv_* são locais de quem chama (escopo dinâmico). O SECRET_SEEN, o TOUCHER_SEEN e o ASK_REASON
# ficam: só negam mais.
state_save() {
  local k
  sv_envv=(); for k in "${!ENVV[@]}"; do sv_envv[$k]="${ENVV[$k]}"; done
  sv_eb="$EFFECTIVE_BRANCH"; sv_cwd="$CWD_HINT"; sv_hd="$HEREDOC_SEEN"
  sv_subs=("${SUBS[@]+"${SUBS[@]}"}")
  sv_clear="$SEG_CLEAR"; sv_unset="$SEG_UNSET"; sv_set="$SEG_SET"
  return 0
}
state_restore() {
  local k
  ENVV=(); for k in "${!sv_envv[@]}"; do ENVV[$k]="${sv_envv[$k]}"; done
  EFFECTIVE_BRANCH="$sv_eb"; CWD_HINT="$sv_cwd"; HEREDOC_SEEN="$sv_hd"
  SUBS=("${sv_subs[@]+"${sv_subs[@]}"}")
  SEG_CLEAR="$sv_clear"; SEG_UNSET="$sv_unset"; SEG_SET="$sv_set"
  return 0
}

# Lista só de textos entre aspas ('A','B' vira QSTR0,QSTR1). No PowerShell, como instrução, ela só
# escreve o array na saída: foreach ($e in @('A','B')) caía no "nome montado" porque o corte no "("
# deixa a lista no começo do segmento. Depois de & ou . (com ou sem parênteses), não: o PowerShell
# junta a lista com espaço e roda o resultado (& ('C:\Program','Files\x.exe')). Entre chaves coladas,
# também não: o bash expande {'git','push'} em git push. O LIST_CTX é o texto sem aspas do analyze que
# chamou; os QSTRn são únicos ali. Só a lista completa conta, como na main: com a vírgula no fim
# ("A", [Fmt]::Png ou "A", ("B") depois do corte no "("), o segmento cai no "nome montado". Conferir os
# itens dessa lista abriu um caso por rodada de revisão ("gi$t", g$('i')t, git$e), e pela decisão do
# Guilherme de 2026-11-15 ela voltou à main; o falso positivo do $bmp.Save("$out\x.png", [Fmt]::Png)
# fica aberto (nota de 2026-11-15). Negam mais que a main: o @ e o $ entre o & e o parêntese
# (& @("C:\Program","Files\git.exe") push, & $(...)), os parênteses aninhados (& (("C:\Program",
# "Files\git.exe")) push, & (@(...)), & @(@(...))) e o iex e o Invoke-Expression, que rodam a lista
# como texto (iex ("git push","x")).
quoted_list() {
  [[ "$1" =~ ^QSTR[0-9]+(,QSTR[0-9]+)+$ ]] || return 1
  local re="[&.]([[:space:]]*[@\$]?\()*[[:space:]]*$1([^0-9]|$)" re_brace="\{$1\}"
  [[ "${LIST_CTX-}" =~ $re ]] && return 1
  [[ "${LIST_CTX-}" =~ $re_brace ]] && return 1
  local ctx="${LIST_CTX-}" l="${1,,}"; ctx="${ctx,,}"
  local re_iex="(^|[^a-z0-9_-])(iex|invoke-expression)([[:space:]]*[@\$]?\()*[[:space:]]*$l([^0-9]|$)"
  [[ "$ctx" =~ $re_iex ]] && return 1
  return 0
}

# A crase nos argumentos (só na ferramenta PowerShell): solta (git push origin `+main, git pu`sh,
# `-`-force) ou entre aspas duplas ("`+main" é +main), ela some e o argumento é outro. Entre aspas simples
# ela é literal e fica.
args_have_backtick() {   # $@ = os tokens do comando; 0 = algum tem crase que o PowerShell tira
  local t rest m n
  for t in "$@"; do
    [[ "$t" == *'`'* ]] && return 0
    rest="$t"
    while [[ "$rest" =~ QSTR([0-9]+) ]]; do
      m="${BASH_REMATCH[0]}"; n="${BASH_REMATCH[1]}"
      [[ "${QT[10#$n]-}" == '"' && "${QS[10#$n]-}" == *'`'* ]] && return 0
      rest="${rest#*"$m"}"
    done
  done
  return 1
}

# A primeira passada é a da main; a segunda (ALIAS_MODE=1), só quando o nome lido difere ou, no
# PowerShell, quando há crase nos argumentos, e só nega. Nela a crase sai também dos argumentos soltos e
# dos textos entre aspas duplas (o QS volta ao que era depois).
RW_HIT=0; ENV2_HIT=0
check_segment() {
  local ALIAS_HIT=0 RW_HIT=0 ENV2_HIT=0
  local seg_stdin0="$SEG_STDIN"   # o < deste comando, guardado antes das leituras de dentro (que zeram o SEG_STDIN)
  local c0="$SEG_CLEAR" u0="$SEG_UNSET" s0="$SEG_SET"
  check_segment_once "$@"
  seg_alias "$@"
  # furos 5: as passadas a mais, com o estado guardado (só negam ou perguntam): sem a palavra reservada do bash (item 1)
  # e com a leitura certa do env (item 6)
  if (( RW_HIT )); then seg_pass 1 "$ENV_PRECISE" "$@"; fi
  if (( ENV2_HIT )); then seg_pass "$RW_MODE" 1 "$@"; fi
  return 0
}
seg_alias() {   # a segunda passada (ALIAS_MODE=1) do comando, quando o nome lido difere; usa o c0/u0/s0 e o ALIAS_HIT de quem chama
  local sv_eb sv_cwd sv_hd sv_clear sv_unset sv_set; local -A sv_envv=(); local -a sv_subs=()
  # a crase do PowerShell: pela ferramenta PowerShell e, na leitura fiel, num PowerShell chamado pelo bash
  local bt="$ALIAS_BT"; if (( FAITHFUL )) && [[ "$SHELL_CTX" == ps ]]; then bt=1; fi
  if (( bt && ! ALIAS_HIT )) && args_have_backtick "${@:2}"; then ALIAS_HIT=1; fi
  (( ALIAS_HIT )) || return 0
  state_save
  SEG_CLEAR="$c0"; SEG_UNSET="$u0"; SEG_SET="$s0"; SUBS=()
  local -a sv_qs=("${QS[@]+"${QS[@]}"}") na=(); local i t
  if (( bt )); then
    for i in "${!QS[@]}"; do if [[ "${QT[i]-}" == '"' ]]; then QS[i]="${QS[i]//\`/}"; fi; done
  fi
  for t in "${@:2}"; do if (( bt )); then t="${t//\`/}"; fi; na+=("$t"); done
  local ALIAS_MODE=1
  check_segment_once "$1" "${na[@]+"${na[@]}"}"
  QS=("${sv_qs[@]+"${sv_qs[@]}"}")
  state_restore
  return 0
}
seg_pass() {   # $1 = RW_MODE, $2 = ENV_PRECISE, $3.. = como o check_segment_once; uma passada a mais, com o estado guardado
  local RW_MODE="$1" ENV_PRECISE="$2"; shift 2
  local ALIAS_HIT=0 RW_HIT=0 ENV2_HIT=0 sv_eb sv_cwd sv_hd sv_clear sv_unset sv_set; local -A sv_envv=(); local -a sv_subs=()
  state_save
  SEG_CLEAR="$c0"; SEG_UNSET="$u0"; SEG_SET="$s0"; SUBS=()
  check_segment_once "$@"
  seg_alias "$@"
  state_restore
  # dentro dela também: if env -a x git … (a palavra e o env) e if g\it … (a palavra e o nome)
  if (( ENV2_HIT && ! ENV_PRECISE )); then seg_pass "$RW_MODE" 1 "$@"; fi
  if (( RW_HIT && ! RW_MODE )); then seg_pass 1 "$ENV_PRECISE" "$@"; fi
  return 0
}

check_segment_once() {
  local depth="$1"; shift
  local ENV_CHDIR=""   # a pasta do env -C deste comando (strip_runners); um nível de dentro tem a sua
  local -a a=("$@") orig=("$@")
  strip_runners "$depth"
  local prog="" raw0="" progr=""
  # progr: o nome da primeira passada, para as regras que liberam (na segunda passada, prog é o nome trocado)
  if (( ${#a[@]} > 0 )); then prog_name "${a[0]}"; prog="$REPLY"; prog_raw "${a[0]}"; progr="$REPLY"; expand "${a[0]}"; raw0="$REPLY"; fi
  local -a args=("${a[@]:1}")
  local x xe xn

  # Texto entre aspas colado no nome do programa (g"it", &"git", "g""it"): não dá para conferir. O
  # programa vindo só de variável no bash ($x push, ${x} push) passa: limite registrado na nota de
  # 2026-11-14 (o & $x e o . $x do PowerShell perguntam, no analyze).
  if [[ "${a[0]-}" =~ QSTR[0-9]+ && ! "${a[0]-}" =~ ^QSTR[0-9]+$ ]] && ! quoted_list "${a[0]}"; then deny "nome de programa montado com aspas (${a[0]})"; fi

  # Qualquer argumento (também os do env, nohup...): segredos, pasta de dados real, arquivos das travas
  for x in "${orig[@]}"; do
    # O norm_path só tira partes do caminho, nunca cria um nome: só pode achar a pasta real ou uma trava num texto
    # que já cite onedrive, pitwall, claude ou git (sem diferença de maiúsculas). Os outros ficam como vieram.
    expand_inline "$x"; xe="$REPLY"; xn="$xe"
    if [[ "${xe,,}" == *onedrive* || "${xe,,}" == *pitwall* || "${xe,,}" == *claude* || "${xe,,}" == *git* ]]; then norm_path "$xe"; xn="$REPLY"; fi
    if [[ "$xe" =~ $SECRET_RE ]] && ! [[ "$xe" =~ $ENV_EXAMPLE_RE ]]; then
      is_secret_toucher "$prog" && deny "ler, copiar ou enviar chave ou .env ($xe)"
      # O InstallerTool recebe o caminho da chave do instalador de propósito (installer-check/installer-sign; antes, o
      # LicenseTool e o FakeSupportServer, que saíram no GR-020). Pelo nome da primeira passada: o installertool.cmd não
      # herda a isenção.
      case "$progr" in dotnet|installertool) ;; *) SECRET_SEEN="$xe";; esac
    fi
    if [[ "$xe" =~ $REAL_DATA_RE || "$xn" =~ $REAL_DATA_RE ]]; then
      # a leitura de logs\ vale se o caminho, como veio e normalizado, fica em logs\ (logs\..\settings.json não)
      if is_reader "$progr" && { ! [[ "$xe" =~ $REAL_DATA_RE ]] || [[ "$xe" =~ [\\/]logs([\\/]|$) ]]; } \
         && { ! [[ "$xn" =~ $REAL_DATA_RE ]] || [[ "$xn" =~ pitwallhud/logs(/|$) ]]; }; then :;   # o more.cmd também não
      else deny "a pasta de dados real (só leitura de logs\\ é liberada)"; fi
    fi
    if [[ "$xe" =~ $GUARD_FILES_RE || "$xn" =~ $GUARD_FILES_RE ]] && is_writer "$prog" "${args[@]+"${args[@]}"}"; then deny "mexer nas travas ($xe): é o Guilherme quem instala"; fi
  done

  # PITWALL_ALLOW_PUSH definida sem ser por atribuição (setx, Set-Item env:...); a atribuição é pega no analyze.
  case "$prog" in
    setx|set-item|si|new-item|ni|set-variable|sv)
      for x in "${args[@]+"${args[@]}"}"; do
        expand_inline "$x"; if [[ "${REPLY^^}" == *PITWALL_ALLOW_PUSH* ]]; then deny "PITWALL_ALLOW_PUSH é só do Guilherme, no terminal dele"; fi
      done;;
  esac

  is_secret_toucher "$prog" && TOUCHER_SEEN="$prog"
  if [[ -n "$SECRET_SEEN" && -n "$TOUCHER_SEEN" ]]; then deny "ler, copiar ou enviar chave ou .env ($SECRET_SEEN, por $TOUCHER_SEEN)"; fi

  if (( RUNNER_DONE || ${#a[@]} == 0 )); then return 0; fi

  # Pipe para um interpretador que lê a entrada: o texto literal da esquerda é conferido como comando
  # (com o estado guardado, como na segunda passada); o resto pergunta. Com o xargs, a entrada vira
  # argumento, não comando (limite registrado).
  if (( PIPE_IN && ! XARGS_SEEN )) && pipe_reads_stdin "$prog" "$raw0" "${args[@]+"${args[@]}"}"; then
    pipe_left "${PIPE_PREV[@]+"${PIPE_PREV[@]}"}"
    if [[ "$REPLY" == "?" ]]; then
      ask "O texto que chega pelo pipe a $prog é executado e não dá para conferir antes (vem de um arquivo, de uma variável ou de outro comando): confira o que vai rodar."
    else
      local pl="${REPLY#=}" esc="$PL_ESC" sv_eb sv_cwd sv_hd sv_clear sv_unset sv_set; local -A sv_envv=(); local -a sv_subs=()
      state_save; SUBS=()
      # o texto é lido como o interpretador que o recebe o lê
      local plc=bash
      case "$prog" in powershell|pwsh|iex|invoke-expression) plc=ps;; cmd) plc=cmd;; esac
      analyze_in "$plc" "$pl" $((depth+1))
      state_restore
      if (( esc )); then ask "O texto que chega pelo pipe a $prog tem escape (\\): o interpretador pode ler outro texto; confira o que vai rodar."; fi
    fi
  fi

  if (( XARGS_SEEN )); then
    # Os argumentos vêm da entrada: o que escreve no git ou no gh é negado; o resto que escreve, perguntado.
    local s1=""; [[ ${#args[@]} -gt 0 ]] && { expand "${args[0]}"; s1="${REPLY,,}"; }
    if [[ "$prog" == git ]]; then
      # -* inteiro: as opções globais (-c, -C, -P, --git-dir...) deixariam o subcomando vir da entrada
      case "$s1" in push|pull|merge|tag|branch|reset|clean|restore|checkout|switch|config|remote|rebase|cherry-pick|revert|am|commit|update-ref|filter-branch|filter-repo|replace|-*)
        deny "xargs git $s1 (os argumentos vêm da entrada e não dá para conferir)";; esac
    fi
    if [[ "$prog" == gh ]]; then deny "xargs gh (os argumentos vêm da entrada e não dá para conferir)"; fi
    if is_writer "$prog" "${args[@]+"${args[@]}"}" || [[ "$prog" =~ ^(rm|del|erase|remove-item|ri|rmdir|rd)$ ]]; then
      ask "Apagar ou escrever pelo xargs (os alvos vêm da entrada): confira o alvo."
    fi
  fi

  if [[ "${raw0,,}" == *.ps1 ]]; then check_script "$raw0"; return 0; fi
  # Revisão do b50edf1 (DEVE 3): o PowerShell roda o roteiro chamado sem a extensão (& 'C:\…\x', C:\…\x, . 'C:\…\x'),
  # e ele passava sem pergunta, na main também. Com uma / ou \ no nome, se o nome com .ps1 existe como arquivo (fora de
  # caminho de rede), é o roteiro: a regra do .ps1. A conferência de sempre continua depois.
  if [[ "$raw0" == *[\\/]* && "$raw0" != *['$%`*?~']* ]]; then
    script_path "$raw0"
    if [[ "$REPLY" != //* && -f "$REPLY.ps1" ]]; then check_script "$raw0.ps1"; fi
  fi
  # Furos 6, segunda parte: o roteiro do bash e do cmd rodado pelo nome (./x.sh, . x.sh, x.cmd, x.bat, cmd /c x.cmd). Só
  # acrescenta a leitura do arquivo; a conferência de sempre continua (o git.cmd é o git na segunda passada).
  case "${raw0,,}" in *.sh) check_script_app "$raw0" sh;; *.cmd|*.bat) check_script_app "$raw0" cmd;; esac

  # O corpo do heredoc não é conferido (é a exceção da regra pelo nome): entregue a um interpretador,
  # ele seria executado sem conferência (bash <<EOF, cat <<EOF | sh, @'...'@ | iex).
  # Só o arquivo de roteiro passa: o powershell -File x.ps1 e o bash x.sh no mesmo comando que um
  # git commit -F - <<'FIM' continuam passando. O ". /dev/stdin" chega aqui com o programa /dev/stdin.
  if (( HEREDOC_SEEN )); then
    # Na segunda passada, o roteiro não libera (o bash.cmd x.sh pode rodar a entrada).
    if [[ "$raw0" =~ $RE_STDIN_PATH ]] || { is_interpreter "$prog" && { (( ALIAS_MODE )) || ! runs_script_file "$prog" "${args[@]+"${args[@]}"}"; }; }; then
      deny "heredoc ou here-string no mesmo comando que $prog sem um arquivo de roteiro (o corpo não é conferido e seria executado); grave o roteiro num arquivo e rode o arquivo"
    fi
  fi

  case "$prog" in
    cd|set-location|sl|pushd|chdir|push-location)
      if (( ! ALIAS_MODE )) && [[ "$prog" != push-location ]]; then expand "${args[0]-}"; CWD_HINT="$REPLY"; fi   # o cd.cmd não muda a pasta
      cd_record "${args[@]+"${args[@]}"}";;   # furos 5, item 2 (só fecha: vale em todas as passadas)
    git)  check_git "${args[@]+"${args[@]}"}"; inline_recheck check_git "${args[@]+"${args[@]}"}";;
    gh)   check_gh "${args[@]+"${args[@]}"}"; inline_recheck check_gh "${args[@]+"${args[@]}"}";;
    powershell|pwsh)
      local i=0 o
      while (( i < ${#args[@]} )); do
        o="${args[i]}"
        if [[ "$o" == -* ]]; then
          ps_opt_kind "$o" "$prog"
          case "$REPLY" in
            # Depois do -File, o laço segue: o primeiro argumento solto do roteiro é conferido como comando
            # implícito. É mais fechado que o PowerShell (que passa tudo ao roteiro) e dá um falso positivo
            # registrado (uma pasta "...\PitWallHUD" vira o app), mas encerrar a leitura aqui abriu brechas
            # em três rodadas (o & solto, colado e colado num redirecionamento). Nota de 2026-11-15.
            file) expand "${args[i+1]-}"; check_script "$REPLY"; (( i+=2 )); continue;;
            command) expand_inline "${args[*]:i+1}"; analyze_in ps "$REPLY" $((depth+1)); return 0;;
            enc) deny "powershell -EncodedCommand (não dá para conferir)";;
            val) (( i+=2 )); continue;;
            *) (( i++ )) || true; continue;;
          esac
        fi
        # primeiro argumento que não é opção: é um .ps1 ou o comando implícito
        expand "${args[i]}"
        if [[ "${REPLY,,}" == *.ps1 ]]; then check_script "$REPLY"; return 0; fi
        expand_inline "${args[*]:i}"; analyze_in ps "$REPLY" $((depth+1)); return 0
      done;;
    bash|sh|zsh)
      if [[ "${args[0]-}" =~ ^-[a-z]*c[a-z]*$ ]]; then expand "${args[1]-}"; analyze_in bash "$REPLY" $((depth+1))
      else
        # furos 6, segunda parte: bash x.sh (o primeiro argumento que não é opção é o roteiro, com qualquer nome)
        local i=0 o sflag=0
        while (( i < ${#args[@]} )); do
          expand "${args[i]}"; o="$REPLY"
          case "$o" in
            --) (( i++ )) || true; break;;
            -o|+o|-O|+O|--rcfile|--init-file) (( i+=2 )); continue;;
            --*|+*) (( i++ )) || true; continue;;
            -*) if [[ "$o" == *s* ]]; then sflag=1; fi; (( i++ )) || true; continue;;
          esac
          break
        done
        if (( i < ${#args[@]} )); then expand "${args[i]}"; o="$REPLY"; else o=""; fi
        if [[ -n "$o" && "$o" != /dev/stdin && "$o" != - ]] && (( ! sflag )); then check_script_app "$o" sh
        elif [[ -n "${seg_stdin0-}" ]]; then
          # revisão 2 (NIT 1): sem roteiro no argumento (bash < x.sh, bash -s < x.sh, bash /dev/stdin < x.sh), o roteiro
          # é o alvo do <, lido da mesma forma
          check_script_app "$seg_stdin0" sh
        fi
      fi;;
    source)
      if (( ${#args[@]} > 0 )); then expand "${args[0]}"; check_script_app "$REPLY" sh; fi;;
    eval)
      # Revisão do b50edf1 (achado novo): o eval do bash roda os argumentos juntados por espaço, e o hook não os
      # conferia (eval git push origin +main passava). Agora o texto é conferido como um comando do bash, com as regras
      # de sempre; com variável, crase ou $(…), o texto que roda não dá para saber antes: pergunta também.
      # Revisão 2 (BLOQUEIA 1): o -- do começo é pulado, e a \ de fora das aspas de cada argumento sai antes de juntar,
      # como o bash faz (eval -- git push …, eval git\ push origin +main passavam). O texto entre aspas fica no QSTRn.
      local -a ea=("${args[@]+"${args[@]}"}"); local et ej=""
      # revisão 3: o -- comparado depois da mesma limpeza do texto (sem a \ e sem as aspas: '--', "--", \--, -\-)
      if (( ${#ea[@]} > 0 )); then et="${ea[0]//\\/}"; expand_inline "$et"; if [[ "$REPLY" == "--" ]]; then ea=("${ea[@]:1}"); fi; fi
      # na leitura fiel, o \; o \| e o \& viram \_ (não separam para o bash); para o eval, que os lê de novo, separam
      for et in "${ea[@]+"${ea[@]}"}"; do if (( FAITHFUL )); then et="${et//\\_/;}"; fi; et="${et//\\/}"; ej+="${ej:+ }$et"; done
      if [[ -n "$ej" ]]; then
        expand_inline "$ej"
        if [[ "$REPLY" == *'$'* || "$REPLY" == *'`'* ]]; then ask "Pode rodar? eval com variável ou \$(…): o texto que roda não dá para conferir antes."; fi
        analyze_in bash "$REPLY" $((depth+1))
      fi;;
    call)
      if (( ${#args[@]} > 0 )); then
        expand "${args[0]}"
        case "${REPLY,,}" in *.cmd|*.bat) check_script_app "$REPLY" cmd;; esac
      fi;;
    cmd)
      # o /r é o mesmo que o /c (cmd /?). Furos 6: o //c do Git Bash (o MSYS troca a // do começo por /, e o cmd recebe o
      # /c) é o /c; vale para o //k, o //r e as outras opções dobradas antes dele (//d //c). Antes, cmd //c git push
      # origin +main passava sem conferência.
      # Revisão 2 (DEVE 1): as opções coladas também (cmd /cgit push …, cmd /c"git push …", cmd /q/c git push …, e o
      # mesmo com //): o argumento /… é lido opção por opção (cada uma com o :valor dela); a primeira c, k ou r começa o
      # comando, com o resto do argumento junto do que vem depois.
      local i=0 t L rest
      while (( i < ${#args[@]} )); do
        t="${args[i]}"; if [[ "$t" == //* ]]; then t="${t#/}"; fi
        while [[ "$t" == /?* ]]; do
          L="${t:1:1}"; L="${L,,}"
          if [[ "$L" == c || "$L" == k || "$L" == r ]]; then
            rest="${t:2}"
            expand_inline "$rest${rest:+ }${args[*]:i+1}"; analyze_in cmd "$REPLY" $((depth+1)); return 0
          fi
          t="${t:2}"; t="${t#"${t%%/*}"}"
        done
        (( i++ )) || true
      done;;
    iex|invoke-expression)
      expand_inline "${args[*]}"; analyze_in ps "$REPLY" $((depth+1));;
    dotnet) check_dotnet "${args[@]+"${args[@]}"}";;
    pitwallhud|pitwall.app) check_app_env "o PitWall HUD";;
    sdksimulator) check_sim_env;;
    start-process|saps|start|invoke-item|ii)
      local tgt="" i=0 o
      while (( i < ${#args[@]} )); do
        o="${args[i],,}"
        if [[ "$o" == "-filepath" || "$o" == "-path" ]]; then expand "${args[i+1]-}"; tgt="$REPLY"; break; fi
        if [[ "$o" != -* && -z "$tgt" ]]; then expand "${args[i]}"; tgt="$REPLY"; break; fi
        (( i++ )) || true
      done
      if [[ -z "$tgt" || "$tgt" == *'$'* ]]; then ask "Pode rodar? Start-Process com alvo que não dá para conferir antes (pode ser o app)."; return 0; fi
      classify_target "$tgt"
      case "$REPLY" in
        app) check_app_env "o PitWall HUD (Start-Process)";;
        sim) check_sim_env;;
        lnk) deny "abrir atalho ($tgt): o atalho instalado abre o app real";;
        shell) deny "Start-Process $tgt (rode o comando direto, para ele ser conferido)";;
      esac
      case "${tgt,,}" in *.cmd|*.bat) check_script_app "$tgt" cmd;; esac
      [[ "${tgt,,}" == *.ps1 ]] && check_script "$tgt";;
    rm|remove-item|ri|del|erase|rmdir|rd)
      # Furos 6 (R6, auditoria de 2026-11-23): o /… só é opção nas do cmd (del, erase, rd, rmdir), e só com uma letra
      # (/s, /q, /f, /p, /a:h). No Git Bash, /c/Users/… é caminho absoluto (o rm -rf /c/… passava sem pergunta), e o
      # rm e o Remove-Item não têm opção com /. Revisão do b50edf1 (NIT 5): só dentro do cmd (cmd /c); pelo PowerShell,
      # rd, rmdir e del são o Remove-Item, e no bash o rmdir é o do coreutils: lá o /x é caminho.
      local rec=0 o p all_temp=1 any=0 cmdopt=0
      case "$prog" in del|erase|rd|rmdir) if [[ "$SHELL_CTX" == cmd ]]; then cmdopt=1; fi;; esac
      for o in "${args[@]+"${args[@]}"}"; do
        case "${o,,}" in
          -r|-rf|-fr|-recurse|-re|-rec|-recu|-recur|-recurs) rec=1;;
          -*) ;;
          /*)
            if (( cmdopt )) && [[ "$o" =~ ^/[A-Za-z?](:[^/\\]*)?$ ]]; then if [[ "${o,,}" == /s ]]; then rec=1; fi
            else any=1; expand "$o"; p="${REPLY,,}"; is_temp_path "$p" || all_temp=0; fi;;
          *) any=1; expand "$o"; p="${REPLY,,}"; is_temp_path "$p" || all_temp=0;;
        esac
      done
      (( any && ! all_temp )) && ask "Apagar fora de pasta temporária: confira o alvo.";
      (( rec && any && ! all_temp )) && ask "Apagar recursivo fora de pasta temporária: confira o alvo.";
      return 0;;
    curl|invoke-webrequest|iwr|invoke-restmethod|irm|wget)
      expand_inline "${args[*]+"${args[*]}"}"; local all="$REPLY"
      if [[ "${all,,}" =~ api\.github\.com/(repos/guidcruz/pitwall-hud|repositories/[0-9]+)(/|$|[[:space:]\?]) || "${all,,}" =~ uploads\.github\.com ]]; then
        if [[ "${all,,}" =~ (-x[[:space:]]*(post|put|patch|delete)|--request|--data|-d[[:space:]]|-method[[:space:]]+(post|put|patch|delete)|-body|-infile|--upload-file|-t[[:space:]]) ]]; then
          deny "escrever no repositório público pela API (releases, conteúdo e configurações são do Guilherme; PR e comentário vão pelo gh pr)"
        fi
      fi;;
  esac
  return 0
}

# A segunda conferência do git e do gh (só nega): o check_git e o check_gh abrem só o token que é inteiro
# entre aspas (expand), e nem isso em todo lugar (o subcomando e as opções do git são lidos crus). O token
# com aspas no meio ficava com o QSTRn (o remoto pub"lico", --fo"rce", -"f", branch -"D", gh pr me"rge",
# -R Guid"cruz/pitwall-hud"), e o token inteiro entre aspas no lugar do subcomando ou da opção também
# (git "push" origin +main, git branch "-D" x, git push origin main "--force", git "-C" . push). Aqui eles
# rodam de novo com cada argumento montado do token cru (expand_inline); pela ferramenta Bash, a \ (escape)
# também sai. Roda quando algum token tem aspas ou escape. O estado que a conferência mexe (a branch do git
# switch) volta ao que era.
inline_recheck() {   # $1 = check_git|check_gh, $2.. = os argumentos crus
  local fn="$1"; shift
  local -a na=(); local t v changed=0
  for t in "$@"; do
    expand_inline "$t"; v="$REPLY"
    if (( ! ALIAS_BT )); then v="${v//\\/}"; fi
    [[ "$v" != "$t" ]] && changed=1
    na+=("$v")
  done
  (( changed )) || return 0
  local sv_eb sv_cwd sv_hd sv_clear sv_unset sv_set; local -A sv_envv=(); local -a sv_subs=()
  state_save
  "$fn" "${na[@]+"${na[@]}"}"
  state_restore
  return 0
}

check_dotnet() {
  local -a args=("$@")
  (( ${#args[@]} == 0 )) && return 0
  expand "${args[0]}"; local sub="${REPLY,,}"
  if [[ "$sub" == *.dll ]]; then
    classify_target "$sub"
    case "$REPLY" in app) check_app_env "o PitWall HUD (.dll)";; sim) check_sim_env;; esac
    return 0
  fi
  if [[ "$sub" == "run" || "$sub" == "watch" ]]; then
    local proj="" i=1 o
    while (( i < ${#args[@]} )); do
      expand_inline "${args[i]}"; o="${REPLY,,}"
      case "$o" in
        --project|-p) expand "${args[i+1]-}"; proj="$REPLY"; break;;
        --project=*)  proj="${o#--project=}"; break;;
        --) break;;
      esac
      (( i++ )) || true
    done
    [[ -z "$proj" ]] && proj="$CWD_HINT"
    if [[ -z "$proj" ]]; then ask "Pode rodar? 'dotnet $sub' sem --project pode abrir o app na tela do Guilherme."; return 0; fi
    classify_target "$proj"
    case "$REPLY" in
      app) check_app_env "o PitWall HUD (dotnet $sub)";;
      sim) check_sim_env;;
    esac
  fi
  return 0
}

# Furos 5, item 2 (ver o c_git): a pasta de cada cd do comando, na ordem. O cd, o pushd, o chdir, o Set-Location, o
# sl e o Push-Location, nas duas ferramentas (só fecha: a mais, o cd que não muda a pasta do shell, como o env cd ou o
# cd.exe, nega a mais). Fora: o cd sem pasta, o cd - e a pasta com variável (não dá para saber). Até 8 pastas.
cd_record() {   # $@ = os argumentos do cd
  local o v="" i=0
  local -a v_args=("$@")
  while (( i < ${#v_args[@]} )); do
    expand_inline "${v_args[i]}"; o="$REPLY"
    case "${o,,}" in
      --) (( i++ )) || true; expand_inline "${v_args[i]-}"; v="$REPLY"; break;;
      -path|-literalpath|-stackname) expand_inline "${v_args[i+1]-}"; v="$REPLY"; break;;
      -?*) (( i++ )) || true; continue;;
    esac
    v="$o"; break
  done
  [[ -z "$v" || "$v" == - || "$v" == *'$'* ]] && return 0
  (( ${#CD_DIRS[@]} < 8 )) && CD_DIRS+=("$v")
  return 0
}
cd_base_check() {   # $@ = os argumentos do git; confere de novo com o git saindo da pasta de cada cd (só nega)
  local i sv_eb sv_cwd sv_hd sv_clear sv_unset sv_set; local -A sv_envv=(); local -a sv_subs=()
  for (( i=0; i<${#CD_DIRS[@]}; i++ )); do
    state_save; GIT_BASE=("${CD_DIRS[i]}"); check_git "$@"; GIT_BASE=(); state_restore
  done
  # com mais de um cd, o shell vai de um para o outro: o caminho inteiro também
  if (( ${#CD_DIRS[@]} > 1 )); then state_save; GIT_BASE=("${CD_DIRS[@]}"); check_git "$@"; GIT_BASE=(); state_restore; fi
  return 0
}

check_git() {
  local -a args=("$@") cpaths=()
  local cpath="" i=0 o k
  # core.hooksPath pelo ambiente: GIT_CONFIG_COUNT + GIT_CONFIG_KEY_<n> + GIT_CONFIG_VALUE_<n>, ou GIT_CONFIG_PARAMETERS
  for k in "${!ENVV[@]}"; do
    if [[ "${k^^}" == GIT_CONFIG_KEY_* || "${k^^}" == GIT_CONFIG_PARAMETERS ]] && [[ "${ENVV[$k],,}" == *core.hookspath* ]]; then
      deny "git com $k=${ENVV[$k]} (desliga o pre-push)"
    fi
  done
  while (( i < ${#args[@]} )); do
    case "${args[i]}" in
      -C) expand "${args[i+1]-}"; cpath="$REPLY"; cpaths+=("$REPLY"); (( i+=2 )); continue;;
      -c) expand "${args[i+1]-}"; [[ "${REPLY,,}" == core.hookspath* ]] && deny "git -c core.hooksPath (desliga o pre-push)"; (( i+=2 )); continue;;
      -c*) expand_inline "${args[i]}"; [[ "${REPLY,,}" == *core.hookspath* ]] && deny "git -c core.hooksPath (desliga o pre-push)"; (( i++ )) || true; continue;;
      --config-env=*) expand_inline "${args[i]}"; [[ "${REPLY,,}" == --config-env=core.hookspath* ]] && deny "git --config-env core.hooksPath (desliga o pre-push)"; (( i++ )) || true; continue;;
      --config-env) expand_inline "${args[i+1]-}"; [[ "${REPLY,,}" == core.hookspath* ]] && deny "git --config-env core.hooksPath (desliga o pre-push)"; (( i+=2 )); continue;;
      --git-dir=*|--work-tree=*|--no-pager|-P|--paginate|-p|--bare|--no-replace-objects) (( i++ )) || true; continue;;
      # As outras opções globais do git (git.c), com o valor separado ou com "=", e as sem valor. O
      # --exec-path sem "=" mostra o caminho e sai: lido sem valor, o que vem depois é conferido.
      --git-dir|--work-tree|--namespace|--super-prefix) (( i+=2 )); continue;;
      --namespace=*|--exec-path=*|--super-prefix=*|--list-cmds=*|--attr-source=*) (( i++ )) || true; continue;;
      --attr-source) (( i+=2 )); continue;;
      --no-optional-locks|--literal-pathspecs|--no-literal-pathspecs|--glob-pathspecs|--noglob-pathspecs|--icase-pathspecs|--no-lazy-fetch|--no-advice|--exec-path|--html-path|--man-path|--info-path|--version|-v|--help|-h) (( i++ )) || true; continue;;
      # Qualquer outra opção antes do subcomando: o laço não sabe se ela leva valor, e o subcomando viria
      # errado (git --foo x push origin +main). Nega, em vez de adivinhar.
      -*) deny "opção do git antes do subcomando que o hook não conhece (${args[i]}): escreva o comando sem ela";;
    esac
    break
  done
  local sub="${args[i]-}"; local -a r=("${args[@]:i+1}")
  # furos 5, item 2: com um cd no comando, o git também é conferido saindo da pasta de cada cd (só nega)
  if (( ${#CD_DIRS[@]} > 0 && ${#GIT_BASE[@]} == 0 )); then
    case "$sub" in commit|merge|pull|reset|rebase|cherry-pick|revert|am|push) cd_base_check "$@";; esac
  fi
  local -a opts=() refs=() rawrefs=(); local t
  for t in "${r[@]+"${r[@]}"}"; do
    if [[ "$t" == -* ]]; then opts+=("$t"); else expand "$t"; refs+=("$REPLY"); rawrefs+=("$t"); fi
  done
  has_opt() { local o; for o in "${opts[@]+"${opts[@]}"}"; do [[ "$o" == $1 ]] && return 0; done; return 1; }
  if [[ -n "$cpath" ]]; then current_branch "$cpath"; else current_branch; fi
  local br="$REPLY"
  local on_main=0; [[ "$br" == "main" || "$br" == "master" ]] && on_main=1
  # Vários -C (git -C <main> -C . commit): o git vai de um para o outro; a branch é a do caminho inteiro. A do
  # último (o que a main olhava) também conta: basta uma ser a main.
  if (( ${#cpaths[@]} > 1 )); then
    current_branch "${cpaths[@]}"; [[ "$REPLY" == "main" || "$REPLY" == "master" ]] && on_main=1
  fi
  # env -C <pasta> git …: o git roda nessa pasta (e vai dela para cada -C). A branch dela também conta, como a dos
  # vários -C: basta uma ser a main. A da sessão continua valendo (como na main), e o HEAD dela vale no push.
  local env_br="" env_main=0
  if [[ -n "${ENV_CHDIR-}" ]]; then
    current_branch "$ENV_CHDIR" "${cpaths[@]+"${cpaths[@]}"}"; env_br="$REPLY"
    if [[ "$env_br" == "main" || "$env_br" == "master" ]]; then on_main=1; env_main=1; fi
  fi

  # O git também escreve nos arquivos: rm, mv, checkout, restore, apply e stash com um argumento das
  # travas é "mexer nas travas" (o restore --staged só mexe no índice e passa).
  case "$sub" in
    rm|mv|checkout|restore|apply|stash)
      if ! [[ "$sub" == restore ]] || ! has_opt "--staged" || has_opt "--worktree" || has_opt "-W"; then
        for t in "${refs[@]+"${refs[@]}"}"; do
          # a própria pasta .claude (git checkout HEAD~3 -- .claude) também, só aqui
          if [[ "$t" =~ $GUARD_FILES_RE || "$t" =~ $RE_CLAUDE_DIR ]]; then deny "mexer nas travas ($t, por git $sub): é o Guilherme quem instala"; fi
        done
      fi;;
  esac

  case "$sub" in
    config)
      # --remove-section e --rename-section aceitam abreviação (--rem, --ren): apagam o [core] inteiro.
      # Fica aqui e não nos nomes: --rem pegaria o git log --remerge-diff.
      for o in "${opts[@]+"${opts[@]}"}"; do
        if [[ "${o,,}" == --rem* || "${o,,}" == --ren* ]]; then deny "git config $o (apaga ou renomeia uma seção, como o [core])"; fi
      done
      local k=-1 n=0
      for t in "${r[@]+"${r[@]}"}"; do expand "$t"; [[ "${REPLY,,}" == core.hookspath* ]] && k=$n; (( n++ )) || true; done
      if (( k >= 0 )); then
        if has_opt "--unset*" || has_opt "--add" || has_opt "--replace-all" || has_opt "--edit" || has_opt "-e"; then deny "git config core.hooksPath (o pre-push é instalado pelo Guilherme)"; fi
        if has_opt "--get*" || has_opt "--list" || has_opt "-l" || has_opt "--show-*"; then return 0; fi
        local -a after=("${r[@]:k+1}"); local v vals=0
        for v in "${after[@]+"${after[@]}"}"; do [[ "$v" != -* ]] && (( vals++ )) || true; done
        (( vals > 0 )) && deny "git config core.hooksPath (o pre-push é instalado pelo Guilherme)"
      fi
      return 0;;
    remote)
      # GR-020: o repositório público virou o do código (é o origin do clone novo); o git remote com a URL dele não é
      # mais negado.
      return 0;;
    merge)
      if has_opt "--abort" || has_opt "--quit" || has_opt "--continue"; then return 0; fi
      local -a mrefs=(); local skip=0
      for t in "${r[@]+"${r[@]}"}"; do
        if (( skip )); then skip=0; continue; fi
        case "$t" in -m|--message|-F|--file) skip=1; continue;; -*) continue;; esac
        expand "$t"; mrefs+=("$REPLY")
      done
      # git -C <worktree> merge main: passa só com um -C, numa branch etapa/ ou ajuste/, trazendo só a main (a
      # mesma regra do merge numa branch de trabalho). O resto com -C continua negado.
      if [[ -n "$cpath" ]]; then
        local mok=1
        (( ${#cpaths[@]} == 1 && ${#mrefs[@]} >= 1 )) || mok=0
        [[ "$br" =~ ^(etapa|ajuste)/ ]] || mok=0
        [[ -z "${ENV_CHDIR-}" || "$env_br" =~ ^(etapa|ajuste)/ ]] || mok=0
        for t in "${mrefs[@]+"${mrefs[@]}"}"; do [[ "$t" =~ ^(origin/)?(main|master)$ ]] || mok=0; done
        (( mok )) || deny "git -C ... merge (com -C, só 'git -C <worktree> merge main' numa branch etapa/ ou ajuste/; o resto, entre na pasta e faça o merge ali, pelas regras)"
        return 0
      fi
      if (( on_main )); then
        if has_opt "--no-ff" && (( ${#mrefs[@]} == 1 )) && [[ "${mrefs[0]}" =~ ^ajuste/[A-Za-z0-9._-]+$ ]]; then return 0; fi
        deny "git merge na main (só 'git merge --no-ff ajuste/<slug>' depois do ok escrito do Guilherme; o resto é PR)"
      fi
      [[ -z "$br" ]] && deny "git merge com HEAD solto"
      for t in "${mrefs[@]+"${mrefs[@]}"}"; do
        [[ "$t" =~ ^(origin/)?(main|master)$ ]] || deny "git merge de '$t' em '$br' (numa branch de trabalho, só trazer a main)"
      done
      return 0;;
    pull)
      local -a prefs=(); for t in "${refs[@]+"${refs[@]}"}"; do [[ "$t" == "origin" ]] && continue; prefs+=("$t"); done
      for t in "${prefs[@]+"${prefs[@]}"}"; do
        if (( on_main )); then [[ "$t" =~ ^(main|master)$ ]] || deny "git pull de '$t' estando na main (é um merge disfarçado)"
        else [[ "$t" =~ ^(main|master)$ || "$t" == "$br" ]] || deny "git pull de '$t' em '$br'"; fi
      done
      return 0;;
    commit)
      if (( on_main )); then
        if [[ -z "$cpath" && -z "${ENV_CHDIR-}" ]] && merge_in_progress; then return 0; fi
        if (( env_main )); then deny "commit na '$env_br' (a pasta do env -C $ENV_CHDIR; trabalhe numa branch)"; fi
        deny "commit na '$br' (trabalhe numa branch; na main, só o commit que fecha um merge em andamento)"
      fi
      return 0;;
    push)
      for o in "${opts[@]+"${opts[@]}"}"; do
        case "$o" in
          --dry-run|-n|--set-upstream|-u|--porcelain|--progress|--quiet|-q|--verbose|-v|--all|--atomic) ;;
          # GR-020: o repositório do código é o público, e uma tag nele é uma versão (criar versão é do Guilherme); o
          # pre-push também nega o envio de refs/tags/
          # (revisão do GR-020.8, NIT 5: o git aceita a abreviação única, --ta e --tag são o --tags; o --fol cai no -*f*)
          --ta*|--follow-tags) deny "git push $o (enviar tag é criar versão, que é do Guilherme)";;
          --no-veri*) deny "git push --no-verify (pula o pre-push; o git aceita a abreviação)";;
          --force*|-f|--delete|-d|--mirror|--prune) deny "git push $o";;
          -*f*) deny "git push $o";;
        esac
      done
      local remote="origin"; (( ${#refs[@]} > 0 )) && remote="${refs[0]}"
      local spec src dst k=1 n
      # Cada refspec é conferido duas vezes: como na main e com as aspas e o escape tirados (etapa/x:"main",
      # src:'main', src:ma"in", src:refs/heads/"main", src:ma\in). O texto montado vem do token cru
      # (rawrefs), porque o expand só abre o token que é inteiro entre aspas; a segunda conferência só nega.
      while (( k < ${#refs[@]} )); do
        expand_inline "${rawrefs[k]}"; n="${REPLY//\\/}"
        for spec in "${refs[k]}" "$n"; do
          [[ "$spec" == +* ]] && deny "git push com refspec forçado ($spec)"
          lead_exp_plus "$spec" && deny "git push com refspec forçado ($spec: com a variável vazia, o refspec começa com +)"
          [[ "$spec" == :* ]] && deny "git push apagando ref ($spec)"
          [[ "${spec,,}" == refs/tags/* || "${spec,,}" == *:refs/tags/* || "${spec,,}" == tag ]] && deny "git push de tag ($spec: criar versão é do Guilherme)"
          if [[ "$spec" == *:* ]]; then
            local hb
            # o HEAD é o da sessão (como na main) e, com env -C, também o da pasta dele
            for hb in "$br" ${ENV_CHDIR:+"$env_br"}; do
              src="${spec%%:*}"; dst="${spec#*:}"; dst="${dst#refs/heads/}"
              [[ "$src" == "HEAD" || "$src" == "@" ]] && src="$hb"
              if [[ "$dst" =~ ^(main|master)$ && ! "$src" =~ ^(refs/heads/)?(main|master)$ ]]; then
                deny "git push de '$src' direto para a $dst (a main só recebe pelo merge)"
              fi
            done
          fi
        done
        (( k++ )) || true
      done
      # GR-020: o push no repositório público (agora o do código) não é mais negado aqui; o pre-push continua negando
      # reescrever ou apagar a main, apagar branch remota e enviar tag.
      return 0;;
    tag)
      if has_opt "-d" || has_opt "--delete" || has_opt "-a" || has_opt "--annotate" || has_opt "-s" || has_opt "--sign" || has_opt "-f" || has_opt "--force" || has_opt "-m" || has_opt "-u"; then deny "git tag (criar ou apagar versão é do Guilherme)"; fi
      if has_opt "-l" || has_opt "--list" || has_opt "-n*" || has_opt "--contains*" || has_opt "--points-at*" || has_opt "--merged*" || has_opt "--no-merged*" || has_opt "--sort*"; then return 0; fi
      (( ${#refs[@]} == 0 )) && return 0
      deny "git tag (criar versão é do Guilherme; para listar use git tag -l)";;
    reset)
      has_opt "--hard" && deny "git reset --hard"
      if (( on_main )); then
        has_opt "--soft" || has_opt "--keep" || has_opt "--merge" && deny "git reset na main (move a main)"
        local first="${refs[0]-}"
        if [[ -n "$first" && "$first" != "HEAD" && "$first" != "--" && ! -e "$first" ]]; then
          deny "git reset $first na main (move a main; o próximo push levaria isso ao servidor)"
        fi
      fi
      return 0;;
    clean)   has_opt "-n" || has_opt "--dry-run" || deny "git clean (apaga arquivos, inclusive o instalador em artifacts\\; use -n para ver)"; return 0;;
    restore)
      if has_opt "--staged" && ! has_opt "--worktree" && ! has_opt "-W"; then return 0; fi
      for t in "${refs[@]+"${refs[@]}"}"; do [[ "$t" == "." || "$t" == ":/" || "$t" == "*" ]] && deny "git restore $t (descarta tudo)"; done
      return 0;;
    checkout|switch)
      for t in "${refs[@]+"${refs[@]}"}"; do [[ "$t" == "." || "$t" == ":/" ]] && deny "git $sub $t (descarta tudo)"; done
      if has_opt "-B" || has_opt "-C"; then for t in "${refs[@]+"${refs[@]}"}"; do [[ "$t" =~ ^(main|master)$ ]] && deny "git $sub -B/-C main (reescreve a main)"; done; fi
      if [[ -z "$cpath" ]] && (( ! ALIAS_MODE )); then   # o git.cmd switch não troca a branch
        if has_opt "-b" || has_opt "-c"; then EFFECTIVE_BRANCH="${refs[0]-}"
        elif (( ${#refs[@]} == 1 )) && ! has_opt "--detach" && ! has_opt "--"; then EFFECTIVE_BRANCH="${refs[0]}"; fi
      fi
      return 0;;
    branch)
      if has_opt "-d" || has_opt "-D" || has_opt "--delete"; then deny "apagar branch (as branches ficam guardadas)"; fi
      if has_opt "-m" || has_opt "-M" || has_opt "--move" || has_opt "-f" || has_opt "--force" || has_opt "-c" || has_opt "-C"; then
        for t in "${refs[@]+"${refs[@]}"}"; do [[ "$t" =~ ^(main|master)$ ]] && deny "renomear ou forçar a main"; done
      fi
      return 0;;
    rebase|cherry-pick|revert|am)
      (( on_main )) && deny "git $sub na main"
      [[ -n "$cpath" && "$sub" != "rebase" ]] && deny "git -C ... $sub"
      return 0;;
    update-ref|filter-branch|filter-repo|replace) deny "git $sub (reescreve refs ou a história)";;
  esac
  return 0
}

# GR-012 (Guilherme, 16/12/2026, na conversa do orquestrador geral: "vamos mudar as travas"): o merge do PR pergunta,
# em vez de negar, só na forma exata  gh pr merge <n> -R Guidcruz/pitwall-hud --merge  (desde o GR-020 o repositório do
# código é o público; antes era o privado, agora arquivado) (o -R ou o --repo, com espaço ou
# com =, em qualquer ordem; o repositório sem diferença de maiúsculas). A conferência é sobre o comando INTEIRO, como
# veio no JSON (cmd_json, antes de qualquer troca): só letras e números ASCII, espaço, / , = e - ; e cada palavra é uma
# das da forma. Assim nenhum disfarce chega ao ask: o eval, o xargs, o bash -c, o cmd //c, o if … fi, o env, o gh.cmd,
# a crase, as aspas, o \ , o ; e o | , o CR e os espaços Unicode têm caracteres fora da lista, e o que vem antes ou
# depois do merge também. Tudo o que não é a forma exata continua negado.
GH_MERGE_CHARS='[abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 /=-]'
gh_merge_exact() {   # 0 = o comando inteiro é a forma exata do merge
  local t="$cmd_json" w v n=0 m=0 r=0 i=3
  [[ -n "$t" && -z "${t//$GH_MERGE_CHARS/}" ]] || return 1
  local -a ws=(); read -r -a ws <<< "$t"
  (( ${#ws[@]} == 6 || ${#ws[@]} == 7 )) || return 1
  [[ "${ws[0]}" == gh && "${ws[1]}" == pr && "${ws[2]}" == merge ]] || return 1
  while (( i < ${#ws[@]} )); do
    w="${ws[i]}"; v=""
    case "$w" in
      --merge) (( m++ )) || true;;
      -R|--repo) v="${ws[i+1]-}"; (( i++ )) || true;;
      -R=*|--repo=*) v="${w#*=}";;
      *) if [[ "$w" =~ ^[1-9][0-9]{0,8}$ ]]; then (( n++ )) || true; else return 1; fi;;
    esac
    if [[ "$w" == -R* || "$w" == --repo* ]]; then
      [[ "${v,,}" == guidcruz/pitwall-hud ]] || return 1
      (( r++ )) || true
    fi
    (( i++ )) || true
  done
  (( n == 1 && m == 1 && r == 1 ))
}

check_gh() {
  local -a rest=("$@")
  expand "${rest[0]-}"; local s1="${REPLY,,}"
  expand "${rest[1]-}"; local s2="${REPLY,,}"
  case "$s1" in
    release)  case "$s2" in create|edit|delete|delete-asset|upload) deny "gh release $s2 (publicar é do Guilherme)";; esac;;
    pr)
      # GR-012: a forma exata pergunta (só na primeira passada, com o nome gh de verdade e fora de palavra reservada); o
      # resto continua negado
      if [[ "$s2" == "merge" ]]; then
        if (( ! ALIAS_MODE && ! RW_MODE )) && [[ "${rest[0]-}" == pr && "${rest[1]-}" == merge ]] && gh_merge_exact; then
          ask "merge do PR: só com o ok escrito do Guilherme na conversa"
        else
          deny "gh pr merge (o merge é do Guilherme)"
        fi
      fi
      # O gh pr close --delete-branch (-d) apaga a branch, e as branches ficam guardadas. No close, o -d só
      # pode vir primeiro num grupo de letras (o -c leva valor: -cdone é o comentário "done").
      if [[ "$s2" == "close" ]]; then
        local o skipc=0; for o in "${rest[@]:2}"; do
          if (( skipc )); then skipc=0; continue; fi   # o texto do -c/--comment (-c "-d")
          expand "$o"
          [[ "$REPLY" == --delete-branch* || "$REPLY" == -d* ]] && deny "gh pr close $REPLY (apaga a branch; as branches ficam guardadas)"
          if [[ "$REPLY" == -c || "$REPLY" == --comment ]]; then skipc=1; fi
        done
      fi;;
    workflow) case "$s2" in run|enable|disable) deny "gh workflow $s2";; esac;;
    run)      [[ "$s2" == "rerun" ]] && deny "gh run rerun";;
    repo)     case "$s2" in delete|edit|rename|archive|sync) deny "gh repo $s2";; esac;;
    secret|variable) case "$s2" in set|delete|remove) deny "gh $s1 $s2 (segredos são do Guilherme)";; esac;;
    api)
      # Revisão do b50edf1 (BLOQUEIA 1): o -i (--include) é a única flag curta sem valor do gh api, e agrupado na frente
      # escondia a que vinha depois (-iXPUT, -iX PUT, -if campo=v, -iq ., -iH x:y, -it x). Uma conferência a mais, com
      # os i do começo de cada grupo tirados (-iXPUT vira -XPUT), roda todas as regras do gh api, também a do público; a
      # leitura de sempre fica como na main (o -i sozinho e o grupo continuam ignorados nela). Só nega a mais.
      local -a ia=(); local ichg=0 it
      for it in "${rest[@]}"; do
        expand "$it"
        if [[ "$REPLY" =~ ^-i+([^i-].*)$ ]]; then ia+=("-${BASH_REMATCH[1]}"); ichg=1; else ia+=("$it"); fi
      done
      if (( ichg )); then check_gh "${ia[@]}"; fi
      local path="" method="get" i=1 implied=0 o repo_opt="" fields=" " has_input=0 explicit=0
      while (( i < ${#rest[@]} )); do
        expand "${rest[i]}"; o="${REPLY,,}"
        # os campos (furos 6, segunda parte: o state do PATCH em pulls/N) e o --input, só guardados; a leitura segue igual
        case "$o" in
          -f|--field|--raw-field) expand "${rest[i+1]-}"; fields+="${REPLY,,} ";;
          -f?*) fields+="${o#-f} ";;
          --field=*|--raw-field=*) fields+="${o#*=} ";;
          --input|--input=*) has_input=1;;
        esac
        case "$o" in
          -x|--method) expand "${rest[i+1]-}"; method="${REPLY,,}"; explicit=1; (( i+=2 )); continue;;
          --method=*)  method="${o#--method=}"; explicit=1;;
          -x?*)        method="${o#-x}"; explicit=1;;
          # o gh api não tem -R/--repo; se tivesse, o repositório viria daqui (o lado fechado). O valor continua
          # sendo lido como antes (pode virar o caminho), como na main.
          -r|--repo)   expand "${rest[i+1]-}"; repo_opt="$REPLY";;
          --repo=*)    repo_opt="${o#--repo=}";;
          -f|--field|--raw-field|--input) implied=1; (( i+=2 )); continue;;
          -f?*|--field=*|--raw-field=*|--input=*) implied=1;;
          -h|--header|-q|--jq|-t|--template|--hostname|--preview|-p) (( i+=2 )); continue;;
          # o --cache leva a duração (furos 6: o --cache 1h virava o caminho); só pula o que parece uma duração, para o
          # caminho logo depois dele (--cache repos/…) continuar sendo lido como na main
          --cache) expand "${rest[i+1]-}"; if [[ "${REPLY,,}" =~ ^[0-9][0-9a-z.]*$ ]]; then (( i+=2 )); continue; fi;;
          -*) ;;
          *) [[ -z "$path" ]] && { expand "${rest[i]}"; path="$REPLY"; };;
        esac
        (( i++ )) || true
      done
      # O método que o gh usa de fato (wm, furos 6): os campos só mudam para POST sem um -X/--method; com -X GET eles vão na
      # URL (gh api -X GET …/pulls -f state=open é uma leitura). A regra do público continua com a leitura da main.
      local wm="${method#=}"   # o -X=PUT (o gh aceita o = na flag curta); a regra do público fica com a leitura da main
      if (( implied && ! explicit )); then wm="post"; fi
      [[ "$method" == "get" && $implied -eq 1 ]] && method="post"
      # {owner}/{repo} (e o :owner/:repo antigo, que o gh ainda aceita) vem do GH_REPO ou do repositório atual.
      # Confere todos (o GH_REPO, o -R e o origin da sessão): basta um ser o público. GR-020: o {owner}/{repo} é trocado
      # pelo público mantendo o resto do caminho (a mensagem e a regra continuam as da escrita no público).
      if [[ "$path" == *"{owner}"* || "$path" == *"{repo}"* || "${path,,}" =~ :(owner|repo)([^a-z0-9_]|$) ]]; then
        local repo pub=0
        for repo in "${ENVV[GH_REPO]-}" "$repo_opt"; do
          is_public_repo "$repo" && pub=1
        done
        remote_url origin; is_public_repo "$REPLY" && pub=1
        if (( pub )); then
          path="${path//\{owner\}/Guidcruz}"; path="${path//\{repo\}/pitwall-hud}"
          path="${path//:owner/Guidcruz}"; path="${path//:repo/pitwall-hud}"
        fi
      fi
      # O GitHub não diferencia maiúsculas no nome: repos/GUIDCRUZ/PITWALL-HUD é o público.
      if [[ "${path,,}" =~ $PUBLIC_API_LC_RE && "$method" != "get" ]]; then deny "gh api $method no repositório público (releases, conteúdo e configurações são do Guilherme; PR e comentário vão pelo gh pr)"; fi
      # Furos 6 (R7, auditoria de 2026-11-23): em qualquer repositório, a escrita que faz o merge, mexe nas refs (apagar
      # ou mover uma branch), na proteção de branch, ou no próprio repositório (apagar, editar). O PUT em pulls/N/merge
      # é o gh pr merge, que é negado.
      if [[ "$wm" != "get" ]]; then
        local ap="${path,,}"
        ap="${ap%%[?#]*}"; [[ "$ap" =~ ^[a-z]+://[^/]*(.*)$ ]] && ap="${BASH_REMATCH[1]}"
        while [[ "$ap" == /* ]]; do ap="${ap#/}"; done
        ap="${ap#api/v3/}"; while [[ "$ap" == *//* ]]; do ap="${ap//\/\//\/}"; done; while [[ "$ap" == */ ]]; do ap="${ap%/}"; done
        # Revisão do b50edf1 (NIT 2): o caminho com /./, /../ ou %xx pode chegar a um dos de baixo sem casar com eles: nega
        if [[ "/$ap/" == */./* || "/$ap/" == */../* || "$ap" =~ %[0-9a-f][0-9a-f] ]]; then deny "gh api $wm $path (caminho com . , .. ou %xx: escreva o caminho direto)"; fi
        if [[ "$ap" =~ $RE_GH_API_GUARDED ]]; then deny "gh api $method $path (merge, refs, proteção de branch ou o próprio repositório: é do Guilherme)"; fi
        # Segunda parte (Guilherme, 23/11, "Recomendados"): criar PR (o POST em …/pulls, que o Orquestrador faz pelo
        # gh pr create), renomear branch e fechar ou reabrir PR (o state em …/pulls/N; o --input, que o hook não lê,
        # conta como state: o lado fechado). Editar o título ou o texto de um PR continua passando.
        if [[ "$ap" =~ ^repos/[^/]+/[^/]+(/pulls|/branches/.+/rename)$ ]]; then deny "gh api $method $path (criar PR ou renomear branch pela API: o PR sai pelo gh pr create; branch é do Guilherme)"; fi
        # revisão 2 (DEVE 2): também em …/issues/N, que fecha o PR do mesmo número (e a issue)
        if [[ "$ap" =~ ^repos/[^/]+/[^/]+/(pulls|issues)/[^/]+$ ]] && [[ "$fields" == *" state="* || $has_input -eq 1 ]]; then
          deny "gh api $method $path com state (fechar ou reabrir PR ou issue pela API é do Guilherme)"
        fi
      fi
      if [[ "$path" == "graphql" ]]; then
        expand_inline "${rest[*]}"; [[ "${REPLY,,}" == *mutation* ]] && deny "gh api graphql com mutation"
      fi;;
  esac
  # GH_REPO apontando para o público com qualquer comando de escrita de release
  local ghr="${ENVV[GH_REPO]-}"
  ghr="${ghr%"${ghr##*[![:space:]]}"}"
  if [[ "${ghr,,}" =~ guidcruz/pitwall-hud(\.git)?/?$ && "$s1" == "release" ]]; then
    case "$s2" in create|edit|delete|delete-asset|upload) deny "gh release no repositório público";; esac
  fi
  return 0
}

# As passadas. A primeira é a da main. As outras só negam ou perguntam a mais (o veredito é o mais fechado: o
# deny sai na hora, e o ask fica guardado), cada uma com o estado do começo:
#  - a leitura do PowerShell (cmd_alt: o CR, os espaços Unicode e as aspas tipográficas), quando o texto muda;
#  - a passada fiel (FAITHFUL=1, sobre o cmd_alt), quando o texto tem o que ela lê de outro jeito (o gatilho,
#    abaixo).
reset_state() {
  ENVV=(); EXPV=(); SHELLV=(); SEG_PRE=(); SEG_CLEAR=0; SEG_UNSET=" "; SEG_SET=" "
  EFFECTIVE_BRANCH=""; CWD_HINT=""; HEREDOC_SEEN=0; SUBS=(); QS=(); QT=()
  SECRET_SEEN=""; TOUCHER_SEEN=""; BRACE_BIG=0; BRACE_WORDS=0; BRACE_CHARS=0; BRACE_OPENS=0; FW_NEST=0; FW_STOP=0
  CD_DIRS=(); GIT_BASE=(); FW_VAR_WORDS=0
  return 0
}
# O gatilho olha o texto cru (também o que está entre aspas, que pode ser um bash -c): uma atribuição com
# ( ) { } < > & no valor (o $( entra pelo parêntese), um {minúsculas}, ou um $( num comando com pipe (o $(…)
# no lugar do programa e a marca do pipe). Sem isso, a passada fiel não acrescenta nada à da main e não roda.
# Revisão do 7e94c89: um valor entre aspas com espaço (Y="a b"}c git push, 'a b', $'a b', a\ b, também dentro de
# um bash -c '…') escondia a atribuição do gatilho. Ele olha também o texto com cada trecho entre aspas e cada
# escape trocado por uma letra, recolhendo primeiro as aspas duplas e depois as simples, e ao contrário.
RE_FAITHFUL_TRIGGER='([A-Za-z_][A-Za-z0-9_]*=[^[:space:]]*[<>{}()&]|\{[a-z]+\})'
RE_QC_DQ='"[^"]*"'; RE_QC_SQ="'[^']*'"; RE_QC_ESC='\\.'
quote_collapse() {   # $1 = texto, $2 = regex do trecho; REPLY = o texto com cada trecho trocado por Q
  local t="$1" m
  while [[ "$t" =~ $2 ]]; do m="${BASH_REMATCH[0]}"; t="${t/"$m"/Q}"; done
  REPLY="$t"
  return 0
}
RE_ASSIGN_ESC='[A-Za-z_][A-Za-z0-9_]*=[^[:space:]]*\\'   # escape no valor (Y=a\;b, Y=a\}b)
# Furos 4: a leitura fiel também lê de outro jeito a crase, o heredoc e o here-string (<<, @' e @"), o $'…' e o
# $"…", o '' , o ${…} e a expansão de chaves; e o que muda onde uma aspa fecha: \" e \' , o # no começo de palavra
# com uma aspa depois na mesma linha, o <# , um $( com aspa dentro e a \ antes da quebra de linha. (Um gatilho mais
# largo, "aspas num texto com mais de um comando", dobrava o tempo de um roteiro longo do PowerShell.)
RE_FW_COMMENT_QUOTE=$'(^|[[:space:];&|(){}])#[^\n]*[\'"]'
RE_FW_SUBST_QUOTE=$'\\$\\([^)]*[\'"]'
RE_FW_BS_LETTER='\\[A-Za-z0-9_./:@%^+-]'
RE_FW_CALLS_SH='(^|[^A-Za-z0-9_-])(ba|z|da|k)?sh([^A-Za-z0-9_-]|$)'
faithful_trigger_new() {   # $1 = texto; 0 = a leitura fiel dos furos 4 pode ler diferente
  if [[ "$1" == *'`'* || "$1" == *'<<'* || "$1" == *"@'"* || "$1" == *'@"'* || "$1" == *"\$'"* || "$1" == *'$"'* \
     || "$1" == *"''"* || "$1" == *'${'* || "$1" =~ $RE_BRACE_CAND ]]; then return 0; fi
  if [[ "$1" == *'\"'* || "$1" == *"\\'"* || "$1" == *'<#'* || "$1" == *$'\\\n'* \
     || "$1" =~ $RE_FW_COMMENT_QUOTE || "$1" =~ $RE_FW_SUBST_QUOTE ]]; then return 0; fi
  # furos 5, item 5: o $(…) colado antes de um + ($(true)+main), que só a variante da leitura fiel lê inteiro
  if [[ "$1" == *')+'* ]]; then return 0; fi
  # furos 6, revisão 2: o eval com \ (eval git\ status\;git\ push …: o \; não separa para o bash, e só a leitura fiel o
  # lê assim)
  if [[ "$1" == *eval* && "$1" == *'\'* ]]; then return 0; fi
  # a \ antes de letra no bash (g\it é o git, no nome do programa): pela ferramenta Bash, ou num texto que chama um bash
  if [[ "$1" =~ $RE_FW_BS_LETTER ]] && [[ "$TOOL" != PowerShell || "$1" =~ $RE_FW_CALLS_SH ]]; then return 0; fi
  return 1
}
faithful_trigger_old() {   # $1 = texto; o gatilho da passada fiel da main (9fec131), sem mudança
  [[ "$1" =~ $RE_FAITHFUL_TRIGGER || "$1" =~ $RE_ASSIGN_ESC || ( "$1" == *'$('* && "$1" == *'|'* ) ]] && return 0
  [[ "$1" == *[\"\'\\]* ]] || return 1
  # confere depois de cada etapa: recolher as aspas de fora ('…' de um bash -c) esconderia o que está dentro
  local d s ds sd x
  quote_collapse "$1" "$RE_QC_DQ"; d="$REPLY"; quote_collapse "$1" "$RE_QC_SQ"; s="$REPLY"
  quote_collapse "$d" "$RE_QC_SQ"; ds="$REPLY"; quote_collapse "$s" "$RE_QC_DQ"; sd="$REPLY"
  for x in "$d" "$s" "$ds" "$sd" "$1"; do
    [[ "$x" =~ $RE_FAITHFUL_TRIGGER ]] && return 0
    quote_collapse "$x" "$RE_QC_ESC"; [[ "$REPLY" =~ $RE_FAITHFUL_TRIGGER ]] && return 0
  done
  return 1
}
analyze "$cmd" 0
if [[ "$cmd_alt" != "$cmd" ]]; then reset_state; analyze "$cmd_alt" 0; fi
# A passada fiel da main (a leitura do cmd, FW_LEGACY: todos os níveis com ela) roda como antes, com o gatilho de
# antes; a dos furos 4 (como o shell da ferramenta lê; sem o campo da ferramenta, as duas leituras) roda a mais, com
# os dois gatilhos. Na revisão do a88760e, a nova no lugar da antiga soltava o que a main negava
# (Y=$(true)#x git push …, $$'…', <<- com tab, $(echo case x)): as duas somadas não soltam nada.
FW_OLD=0; FW_NEW=0
if faithful_trigger_old "$cmd_alt"; then FW_OLD=1; FW_NEW=1; elif faithful_trigger_new "$cmd_alt"; then FW_NEW=1; fi
if (( FW_OLD )); then
  reset_state; FAITHFUL=1; FW_LEGACY=1; SHELL_CTX=cmd; analyze "$cmd_alt" 0; FAITHFUL=0; FW_LEGACY=0
fi
# Comando de mais de 16 KB: a passada nova não roda e o hook pergunta (o motivo vai na frente). Ela dobrava o tempo de
# um comando grande, que a leitura da main já leva dezenas de segundos para ler (41 KB de ${a}: 31 s na main, 60 s com
# ela), e o hook que estoura o tempo perde a pergunta. A leitura da main e a passada antiga leem o comando inteiro.
FW_TEXT_MAX=16384
if (( FW_NEW && ${#cmd_alt} > FW_TEXT_MAX )); then
  FW_NEW=0
  ask_front "Comando grande demais para a leitura fiel (mais de 16 KB): o hook não confere os furos que só ela pega; confira o que vai rodar."
fi
if (( FW_NEW )); then
  case "$TOOL" in Bash) FW_CTXS=(bash);; PowerShell) FW_CTXS=(ps);; *) FW_CTXS=(bash ps);; esac
  for SHELL_CTX in "${FW_CTXS[@]}"; do
    reset_state; FAITHFUL=1; analyze "$cmd_alt" 0; FAITHFUL=0
  done
  # Furos 5, itens 3 e 4: a passada dos heredocs (FW_HDMODE=1), a mais e só no bash, sobre o texto com o tab de verdade:
  # o <<- tira só os tabs, e o corpo espera a aspa, a crase, o $( e a \ do fim da linha. Roda com um <<- no texto ou
  # quando a passada de antes viu um heredoc assim (FW_HD2). A leitura dos furos 4 (os dois fins aceitos, o corpo na
  # linha seguinte) continua nas passadas de cima: a soma das duas não solta o que a main nega.
  if [[ " ${FW_CTXS[*]} " == *" bash "* ]] && { (( FW_HD2 )) || [[ "$cmd_alt" == *'<<-'* ]]; }; then
    alt_read "${cmd_tab//\\t/$'\t'}" $'\t'; cmd_fw="$REPLY"
    reset_state; FAITHFUL=1; FW_HDMODE=1; SHELL_CTX=bash; analyze "$cmd_fw" 0; FAITHFUL=0; FW_HDMODE=0
  fi
fi

if [[ -n "$ASK_REASON" ]]; then
  r="${ASK_REASON//\\/\\\\}"; r="${r//\"/\\\"}"
  printf '{"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"ask","permissionDecisionReason":"%s"}}\n' "$r"
fi
exit 0
