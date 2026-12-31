# Travas e skills (2026-11-03)

Caminho completo (`etapa/travas-e-skills`), decisão 11 da auditoria geral de 2026-11-02 e os achados D1, D4, D5, D6,
D8, D9 e D10 do eixo D (processo), aprovados pelo Guilherme, mais o falso positivo do `2>&1` achado no caminho. Só
`.claude/`, `.gitattributes`, a linha do "ok" em `docs/decisoes.md` e esta nota; nada do app.

- **A regra pelo nome (decisão do Guilherme na quinta revisão).** Qualquer comando cujo texto, inclusive o que está
  entre aspas e dentro de `$(...)`, cite `PITWALL_ALLOW_PUSH`, `GIT_CONFIG_` (`COUNT`, `KEY_<n>`, `PARAMETERS`,
  `GLOBAL`...), `core.hooksPath`, `insteadOf` (pega o `pushInsteadOf`), `include.path` ou `includeIf.` é negado,
  sem diferenciar maiúsculas e ignorando aspas e escapes colados no meio (`core."hooks"Path`, ``core.hooks`Path``,
  `core.hooks^Path`). O motivo diz o que fazer: procurar o texto pela ferramenta Grep (não passa pelo hook) e
  escrever mensagem de commit ou PR por heredoc ou `-F`/`--body-file`. A única exceção é o corpo de heredoc e de
  here-string, que o hook já tira antes; para ela não virar porta, é negado todo interpretador no mesmo comando que
  um heredoc ou here-string (`bash`, `sh`, `python`, `perl`, `node`, `powershell`, `cmd`, `iex`, `wsl`, `source`),
  e o corpo que executa (marcador sem aspas, `<<FIM`, com `$(` ou crase, e o `@"..."@` com `$(`). A única exceção
  é rodar um arquivo de roteiro (`bash x.sh`, `python x.py`, `powershell -File x.ps1`, o `.ps1` implícito) que não
  seja a entrada (`-`, `/dev/stdin`, `/dev/fd/0`, `/proc/self/fd/0`): o `git commit -F - <<'FIM'` seguido do
  `ensure-bom.ps1` ou da bateria passa. O `~/.gitconfig` e o `~/.config/git/config` entraram na lista das travas,
  como o `.git/config`.
- **Sexta revisão, as três últimas:** o git aceita a abreviação única de uma opção longa, então `--no-veri` e
  `--no-verif` pulavam o pre-push, como o alias `-c "alias.p=push --no-verify"`: o `no-veri` entrou nos nomes, e o
  `check_git` nega `--no-veri*`. O `git config --remove-section core` (ou `--rename-section`, ou sem os traços)
  apagava o `core.hooksPath` sem citá-lo: `remove-section` e `rename-section` entraram nos nomes. E o próprio git
  escrevia nos arquivos das travas: `git rm`, `mv`, `checkout`, `restore`, `apply` e `stash` com um argumento das
  travas passam a ser "mexer nas travas" (o `restore --staged`, só no índice, passa; o `checkout <commit>~1 --
  <arquivos de código>` do testador também). O `git rm --cached` + `git checkout HEAD --` que esta branch usou para
  passar os `.sh` a LF agora seria negado, e está certo: é o Guilherme quem faz.
- **Sétima revisão, o que completava as três:** o `git config` também aceita `--rem core` e `--ren core velho`
  (abreviações de `--remove-section` e `--rename-section`); o `check_git` nega qualquer opção do `config` que comece
  por `--rem` ou `--ren`, sem pôr nos nomes (o `--rem` pegaria o `git log --remerge-diff`). O laço do git escritor
  passa a negar também a própria pasta (`git checkout HEAD~3 -- .claude`, `-- .claude/`, `git restore -s HEAD~3
  .claude`). E a trava do heredoc da sexta rodada, que só negava o interpretador lendo a entrada, deixava passar
  `$s = @'...'@; iex $s`, `powershell -Command $s`, `bash -c "$(cat <<'FIM' ...)"`, `| wsl bash`,
  `source /dev/stdin`, `bash /dev/stdin` e `| perl -ne`: a lógica foi invertida (nega todo interpretador, menos o
  arquivo de roteiro).
  - **Por que pelo nome:** as quatro primeiras rodadas fecharam a família por forma (`NOME=`, `$env:NOME =`,
    `export`/`declare`, `$Env:`, `+=`, `${env:...}`) e cada revisão achou outra (`Set-Item Env:\...`,
    `New-Item -Path Env:/...`, `Set-Location Env:` + o nome solto, `[Environment]::SetEnvironmentVariable`), até
    um comando aceito que desligava o pre-push e desviava o push para o público com `url.<público>.pushInsteadOf`.
    Pelo nome, a forma não importa. As regras por forma continuam como camada extra.
  - **O lado fechado:** até ler é negado (`git config --get core.hooksPath`, `grep` com ou sem aspas, `git log
    --grep`); quem precisa ler usa a ferramenta Read no `.git/config` ou a Grep (o `.claude/agents/auditor.md`,
    que confere o `core.hooksPath`, passou a dizer isso). Os comandos comuns do processo não
    mudam (status, diff, log, add, commit e push de branch, merge main, `gh pr create`/`view`, dotnet, `ensure-bom`,
    a bateria e a leitura de `logs\`); há casos na bateria para cada um.
- **Três brechas do `pre-push` (D1)** no `.claude/hooks/guard.sh`:
  - `git --config-env=core.hooksPath=<var>` (e `--config-env core.hooksPath=...`) passava sem conferência; agora é
    negado como o `-c core.hooksPath`. O `-c"core.hooksPath=..."` colado com aspas também escapava e foi fechado.
  - `GIT_CONFIG_COUNT` + `GIT_CONFIG_KEY_<n>=core.hooksPath` + `GIT_CONFIG_VALUE_<n>` (bash, `export` ou `$env:`)
    entravam na lista de variáveis e ninguém olhava; agora definir `GIT_CONFIG_COUNT` ou `GIT_CONFIG_KEY_<n>`, em
    qualquer posição e com qualquer valor, é negado (o `git -c` com a chave à vista continua). O
    `GIT_CONFIG_PARAMETERS` é a mesma porta e entrou junto.
  - `PITWALL_ALLOW_PUSH` é a chave que o `.githooks/pre-push` reserva ao Guilherme; qualquer comando que a defina
    (atribuição, `export`, `$env:`, `env`, `setx`, `Set-Item env:`) é negado: "é só do Guilherme, no terminal dele".
- **Programas que só executam o seguinte** (`env`, `command`, `nohup`, `time`, `timeout`, `stdbuf`, `winpty`, `exec`,
  `nice`, `xargs`): o hook
  conferia o `env` e não o `git` depois dele, e `env git push origin +main` passava. Agora o comando que vem depois é
  conferido como se fosse o primeiro. As atribuições do `env` entram nas variáveis; o `env -i` e o `env -u X` contam
  para o ambiente de teste do app (um `env -i` antes do app tira o `PITWALL_*` e o app é negado); o `env -S "..."` é
  conferido como comando. No `xargs` os argumentos vêm da entrada: `git` que escreve (push, merge, tag, branch...) e
  `gh` são negados (também o `xargs git -<opção global>`, que deixaria o subcomando vir da entrada), e quem apaga ou
  escreve arquivo é perguntado. O `timeout` sempre tira um token como duração, seja qual for o formato (`60`, `1m`,
  `1e3`, `inf`, `0x10`, `+5`: conferir o formato deixava o comando passar, na segunda revisão); só um argumento que
  começa com `/` deixa o comando como está, que é o `timeout /t 5` do Windows. O `{}` do `xargs -I {}` e do `find -exec` deixou de ser cortado como bloco do
  PowerShell, e o que vem depois de um `{}` é conferido também como comando próprio: na primeira versão disto,
  `if (1) {}git push origin +main` passava (o revisor achou; era negado na main). Esses programas são do Git Bash;
  no PowerShell eles só existem se o `usr\bin` do Git estiver no PATH, e aí a conferência é a mesma.
- **`NOME=valor`, em duas regras:** as variáveis das travas (`PITWALL_ALLOW_PUSH`, `GIT_CONFIG_COUNT`,
  `GIT_CONFIG_KEY_<n>`, `GIT_CONFIG_PARAMETERS`, sem diferenciar maiúsculas no nome) são negadas em qualquer posição
  fora das aspas, como `NOME=` ou `$env:NOME` seguido de `=`. É o lado fechado: um `grep -n PITWALL_ALLOW_PUSH=1`
  sem aspas é negado, e com aspas passa. As outras variáveis (o ambiente de teste do app) só contam antes do
  programa, e depois de `export`, `set` do cmd e `env`. A primeira tentativa desta rodada passou o "só antes do
  programa" para todas e abriu `x=1 PITWALL_ALLOW_PUSH=1 git push`, `declare -gx`, `export -n`, `builtin export` e
  `$null = $env:... = 1`; a segunda revisão achou. O `$env:` vale também como `$Env:` e `$ENV:`, porque o
  PowerShell não diferencia maiúsculas, inclusive no ambiente de teste do app. A terceira revisão achou o `$env:` com
  `+=` separado e com `${env:...}` (no PowerShell, `+=` numa variável vazia dá "1"); agora qualquer token fora das
  aspas que contenha `env:` seguido de uma variável das travas é negado, sem olhar o operador: `$env:X += 1`,
  `${env:X} = 1`, `($env:X = 1)`, e também só ler (`echo $env:PITWALL_ALLOW_PUSH`).
- **Falha aberta no Git Bash 5.3, desde a migração:** o bash 5.3 vem com o `patsub_replacement` ligado, e o `&` no
  texto de troca do `${t/QSTR0/...}` virava o próprio padrão. Um `git commit -m "A & B"` dava laço infinito, e um
  `-m "y 2>&1"` caía no `set -u`: o hook saía com 1, o `trap ERR` não pegava, e o comando rodava sem conferência (o
  revisor viu isso na trava instalada). Corrigido: o hook desliga o `patsub_replacement`, o `expand_inline` monta o
  texto por pedaços (também não relê o que inseriu, então um "QSTR0" entre aspas não dá mais laço) e um `trap EXIT`
  transforma qualquer saída que não seja 0 nem 2 em 2, com "erro interno do hook". A bateria roda o hook com
  `timeout 15` (um laço vira falha) e força um erro interno para provar que sai com 2.
- **`>|`:** vira `>` antes de cortar no `|`, e `echo x >| .claude/settings.json` passa a ser negado.
- **Falso positivo do `2>&1`:** `git pull 2>&1` na main era negado como "git pull de '2>&1'". Os redirecionamentos
  (`>`, `>>`, `1>`, `2>`, `&>`, `*>`, `<`, `2>&1`, `2>/dev/null`, `2>$null`, alvo colado ou separado) saem dos
  argumentos na separação dos tokens.
- **O alvo do redirecionamento é conferido à parte:** `echo x > .git/pitwall-guard.sh` ou `> .claude/settings.json`
  passavam (o `echo` não é "writer"); agora escrever num arquivo das travas por redirecionamento é "mexer nas travas".
  Vale também para a pasta de dados real (escrever nunca; ler só `logs\`) e para chave ou `.env` (nem ler pelo `<`).
  O `.git/config` entrou na lista das travas: é nele que mora o `core.hooksPath`, e um `>> .git/config` ou um
  `Add-Content .git\config` o desligava.
- **A "decisão 5" solta no hook (D10):** o comentário passou a dizer "decisão de 2026-11-02 sobre a chave de
  desenvolvimento, `docs/decisoes.md`" (a numeração da auditoria não existe na tabela).
- **Bateria (`.claude/hooks/test-guard.sh`):** aceita o caminho do hook por parâmetro (padrão: o versionado), para
  rodar também contra a cópia instalada, e grava o erro de cada caso na pasta temporária dela (duas baterias juntas
  não se atrapalham). De 155 para 429 casos, todos passando. Contra o hook da main, os casos das brechas e dos
  redirecionamentos dão 38 falhas; contra o de `854c614`, os dos prefixos dão 25; contra o de `4c015ca` (reprovado
  na primeira revisão), os dela dão 27, entre eles os laços e a saída 1; contra o de `8287e03` (reprovado na
  segunda), os dela dão 21; contra o de `6eb4193` (reprovado na terceira), os do `env:` dão 6; contra o de
  `5c40dd4` (reprovado na quarta), os da regra pelo nome dão 29; contra o de `333d5db` (reprovado na quinta), os da
  sexta dão 16 (os 14 casos novos e os 2 falsos positivos da trava do heredoc); contra o de `0b5b011` (reprovado na
  sexta revisão), os da sétima dão 24 (os 21 da sétima rodada e os 3 da pasta `.githooks` da revisão final, que
  também falham contra `bdb26d4`).
- **CRLF nos `.sh` e a falta de `.gitattributes` (D8):** `.gitattributes` novo com `*.sh text eol=lf` e
  `.githooks/* text eol=lf`. A cópia de trabalho dos `.sh` e do `pre-push` estava em CRLF, e é dela que o Guilherme
  copia ao reinstalar; agora está em LF. Os `.ps1` ficam como estavam (LF no índice, CRLF com BOM na cópia de
  trabalho, pelo `core.autocrlf`).
- **O "ok" sem rastro (D4):** o `/ajuste` põe a segunda linha `-m "Ok do Guilherme em <data>, nesta conversa."` no
  merge local, e o auditor confere o merge por essa linha na mensagem, não pelo diário. A linha da decisão em
  `docs/decisoes.md` deixou de dizer "a fazer".
- **O aviso antes da pergunta fora das skills (D5):** o `/ajuste` avisa qual pergunta vem e a resposta esperada antes
  do merge e do push; o `/etapa`, antes do push, do `gh pr create` e do `race-launch.ps1`. De quebra, o `/status`
  fecha igual ao `CLAUDE.md` (palavra ao lado do emoji, "🙋 esperando você", legenda embaixo da tabela).
- **O `docs/<slug>` no desenvolvedor (D6):** saiu da lista de branches do `.claude/agents/desenvolvedor.md`; nenhum
  fluxo usa.
- **O `git -C` do worktree só pelo PowerShell (D9):** o `allow` do `.claude/settings.json` tinha só o
  `PowerShell(git -C *pitwall-hud-teste*)`, largo o bastante para liberar um `push` sem pergunta. Agora as duas
  ferramentas têm as mesmas regras estreitas: `fetch`, `checkout --detach`, `checkout <commit> -- <arquivos>` (o
  teste de regressão do testador, que volta os arquivos um commit e depois devolve), `status`, `log`, `show`,
  `diff`, `ls-files` e `rev-parse` no worktree.

**Depois do merge, o Guilherme reinstala a trava** (no terminal dele, na raiz do repositório, já na main):

```
cp .claude/hooks/guard.sh .git/pitwall-guard.sh
"C:/Program Files/Git/bin/bash.exe" .claude/hooks/test-guard.sh .git/pitwall-guard.sh
```

A segunda linha roda a bateria contra a cópia instalada; tem de terminar com "falharam: 0".

**Modelo de ameaça** (também no cabeçalho do `guard.sh` e em `docs/papeis.md`): a trava pega o engano e o atalho de
um agente, não um agente que monte um comando de propósito para burlá-la. Contra isso, as camadas são o `CLAUDE.md`,
os portões (revisor, testador, auditor) e o Guilherme. Os limites abaixo ficam por isso, registrados.

**Limites que ficam** (a trava casa pelo texto do comando; as outras camadas são o `settings.json` e o `pre-push`).
Para mensagem de commit e PR, use heredoc com aspas no marcador (`<<'FIM'`) ou arquivo (`-F`, `--body-file`).
- **Marcador de heredoc falso esconde as linhas seguintes:** o hook acha que um heredoc começou e não confere o
  resto. Exemplos: `git status # <<X` (o `<<` num comentário), `echo '<<X'` (entre aspas simples), `cat <<<palavra`
  (here-string do bash), `echo $((1<<X))` (o deslocamento da aritmética), `cat <<"F"IM` (marcador montado com
  aspas); e um `@'` no fim de qualquer linha (`echo 'mail@'`, `git status # @'`), que parece abrir um here-string
  do PowerShell.
- **O here-string do bash não conta como heredoc:** `bash <<<'git push ...'` passa, porque o `<<<` não liga a
  trava do heredoc com interpretador (já era assim antes), como o `cat <<<palavra` acima.
- **Corpo de heredoc executado por outro caminho:** `eval "$(cat <<'X' ... X)"`, `. <(cat <<'X' ... X)` (o
  `source <(...)` é negado, o `.` não: ele sai na separação dos tokens), `cat <<'X' | xargs git` ou `| xargs env` (o
  comando vem da entrada) e `. ([scriptblock]::Create(@'...'@))`. O `cat <<'X' | . /dev/stdin` é negado (está na
  bateria).
- **Interpretador que o hook não reconhece:** `| python -W ignore` e `| perl -I lib` passam (a opção com argumento
  faz o argumento ser lido como o arquivo de roteiro), e `python3.12` passa (a versão no nome fica fora da lista).
- **Falso positivo aceito:** `bash -ex tools/x.sh` no mesmo comando que um commit por heredoc é negado (o `-e` do
  bash conta como código), e a mensagem diz o que fazer ("grave o roteiro num arquivo e rode o arquivo"); rodar o
  roteiro num comando separado do commit também resolve.
- **Expansão de chaves do bash:** `env PITWALL_ALLOW_PU{SH,SH}=1 git push` monta o nome na hora.
- **Nome montado em tempo de execução:** por variável (`a=core.hooks; git -c ${a}Path=x`), por substituição vazia
  (`core.hooks$()Path`) ou por escape ANSI-C (`$'core.hooks\x50ath'`).
- **Roteiro num arquivo:** gravado e rodado no mesmo comando ou no seguinte (`cat <<'FIM' > x.sh ... FIM` e depois
  `bash x.sh`); o hook não lê o arquivo, e o arquivo de roteiro é a exceção da trava do heredoc.
- **O git escrevendo nas travas sem citá-las:** `git apply x.patch` e `git stash pop` podem mudar os arquivos das
  travas, porque o hook não lê o conteúdo do patch nem do stash; `git checkout <commit> -- *` pelo PowerShell, onde
  o `*` chega ao git como pathspec e pega também `.claude` e `.githooks`; e o curinga logo abaixo da pasta,
  `git checkout HEAD~3 -- .claude/*` ou `-- .claude/h*`. O `git checkout <commit> -- .` e o `-- :/` já são negados
  ("descarta tudo"), e a própria pasta também (`-- .claude`, `-- ./.githooks`, `-- :/.githooks`).
- **Opção do `git config` entre aspas:** `git config "--rem" core` passa (o `--rem` sem aspas é negado).
- **O git executando outro programa pelo `-c`:** `-c alias.x="!sh x.sh"` (sem nenhum dos nomes), `core.fsmonitor`,
  `core.pager` e `core.sshCommand` (`git -c core.fsmonitor=<programa> -C ../pitwall-hud-teste status`).
- **`xargs` montando o comando:** `xargs -I % bash -c "git push origin %"`.
- **Outro repositório:** `GIT_DIR=<outro>.git git push` ou `--git-dir`, com outra configuração.
- **`Remove-Item env:X`** leva a pergunta do "apagar fora de pasta temporária", como antes, embora não apague
  arquivo.
