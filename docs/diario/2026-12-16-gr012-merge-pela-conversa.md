# Etapa só de regras: o merge do PR pergunta na conversa (2026-12-16)

## Estado final
- **Feito**, sem tela e sem código do app: o `gh pr merge` deixa de ser sempre negado pela trava e
  passa a **perguntar** só na forma exata `gh pr merge <n> -R Guidcruz/pitwall-src --merge`
  (`-R` ou `--repo`, com espaço ou `=`, em qualquer ordem; o repositório sem diferença de
  maiúsculas). Motivo da pergunta: "merge do PR: só com o ok escrito do Guilherme na conversa".
- Continua negado: sem repositório ou com outro (o público também), sem número, dois números,
  branch ou URL no lugar dele, `--admin`, `--auto`, `--disable-auto`, `--delete-branch`/`-d`,
  `--squash`/`-s`, `--rebase`/`-r`, sem `--merge`, qualquer opção a mais, todos os disfarces e o
  `gh api …/pulls/<n>/merge`.
- `CLAUDE.md` › Como o trabalho anda: o merge pela conversa, com o portão verde e o ok escrito; o
  GitHub continua valendo.
- Bateria: seção v25, 133 conferências novas (10 `ask`, 119 `deny`, 3 `allow` e o motivo da
  pergunta); `test-guard.sh` com 1897 passaram e 0 falharam. Contra o hook da `main`, só os 11
  do `ask` mudam (1886 e 11): os 1764 casos de antes dão o mesmo resultado.
- Depois do merge, o Guilherme reinstala a trava: `cp .claude/hooks/guard.sh .git/pitwall-guard.sh`.

_Andamento (16/12/2026)_

Pedido do Guilherme na conversa do orquestrador geral: "em vez de eu entrar no navegador para dar
o merge delete nao consegue so pedir confirmacao aqui?"; e, depois da proposta, "vamos mudar as
travas" (a frase que autoriza mudar os arquivos de regra). GR-012, subtarefa 1. Branch
`etapa/gr-012-merge-pela-conversa`, da `main` em `027b20c`, no worktree
`C:\Users\guidc\pw-wt\gr-012-merge-pela-conversa`. Caminho: etapa só de regras (revisor e PR, sem
testador). A parte do orquestrador geral (o `settings.json` sem o "não" do merge no `pitwall-src`)
é a subtarefa 2, de lá.

Como a forma exata é reconhecida (`gh_merge_exact`, chamada pelo `check_gh`): a conferência é sobre
o comando **inteiro, como veio no JSON** (`cmd_json`, guardado antes de qualquer troca), e não
sobre os argumentos que a leitura montou. O texto só pode ter letras e números ASCII, espaço, `/`,
`=` e `-` (a lista é escrita letra a letra, sem intervalo, para não depender da localidade), e as
palavras têm de ser `gh pr merge` seguidas de um número (1 a 9 dígitos, sem zero na frente), um
`--merge` e um repositório, cada um uma vez só. Por isso nenhum disfarce chega à pergunta: o
`eval`, o `xargs`, o `bash -c`, o `powershell -Command`, o `cmd //c`, o `iex`, o `if … fi`, as
chaves e os parênteses, o `env`/`nohup`/`timeout`, o `gh.cmd` e o `gh.exe`, a crase, as aspas, a
`\`, o `;`, o `|`, o `&`, o redirecionamento, o `#`, o CR, o tab e os espaços Unicode têm um
caractere ou uma palavra fora da lista. Além disso, o `check_gh` só pergunta na primeira passada
(`ALIAS_MODE=0`) e fora da passada da palavra reservada (`RW_MODE=0`); em todo o resto, o motivo
de antes: "gh pr merge (o merge é do Guilherme)".

Achado fora do escopo (igual na `main`, não muda com esta etapa): o nome do programa ou o
subcomando vindo de `` `…` `` ou `$(…)` no bash (`` `echo gh` pr merge 3 ``, `$(echo gh) pr merge 3
--admin`, `` gh pr `echo merge` 3 ``) e o caminho com `\ ` (`/c/Program\ Files/GitHub\ CLI/gh pr
merge 3`) passam pela trava sem pergunta, para qualquer `gh`. O programa montado no bash é o limite
registrado na nota de 2026-11-14; o caminho com `\ ` parece não estar registrado. Nenhum chega à
pergunta do merge; ficam como comentário na v25 da bateria, e a decisão de fechar é do Guilherme.
