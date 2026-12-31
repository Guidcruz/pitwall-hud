# Os furos registrados do hook (2026-11-15)

Etapa `etapa/hook-furos`. Fecha três dos quatro furos que a nota `2026-11-15-hook-falsos-positivos.md` registrou como
"já valem na `main`, proposta para uma etapa futura". O quarto (o JSON entre aspas depois de um parâmetro do `-File`)
ficou como na `main`, por decisão do Guilherme, porque não fecha sem soltar algo que a `main` nega. A pedido do
Orquestrador, antes da revisão, entraram também a crase do PowerShell nos argumentos (item 1b), o furo mais grave que
esta etapa tinha registrado, o refspec com aspas no meio (item 1c), achado no caminho, e o resto da família (item 1d:
os argumentos do git e do gh com aspas no meio). Sem caixa no roadmap. Só
mudaram o `.claude/hooks/guard.sh` e a bateria `test-guard.sh`. A trava instalada (`.git/pitwall-guard.sh`) fica como está até o
Guilherme reinstalar depois do merge.

**A regra da etapa:** nada que a `main` nega passa a ser liberado. O comparador das revisões de hoje roda a `main` e a
branch lado a lado, com todas as sondas antigas e as novas. Toda diferença vai para o lado mais fechado.

## O que fechou

### 1. A crase do PowerShell no nome do programa

`` g`it push origin +main ``, `` & "g`it" push … `` e `` Start-Process "g`it" … `` passavam: no PowerShell, a crase
fora das aspas simples é escape e some, e o hook lia o nome com ela.

- **Uma segunda passada, que só nega.** A primeira passada continua a da `main`. Quando o nome do programa, como o
  PowerShell o lê, difere do nome da primeira passada (`ALIAS_HIT`), o mesmo comando é conferido de novo com o nome
  trocado (`ALIAS_MODE=1`). O `prog_name` e o `classify_target` (o alvo do `Start-Process`, o `.dll` do `dotnet`, a
  pasta do `dotnet run`) fazem a troca.
- **Só na ferramenta PowerShell.** O hook passou a ler o `tool_name` do JSON. Na ferramenta Bash, a crase é
  substituição de comando, e o nome fica como está. Sem o campo, vale o lado fechado (como no PowerShell).
- **O que sai a mais:** a crase em qualquer posição do nome (`` gi`t ``, `` `git ``, `` g``it ``, o caminho
  `` C:\Git\cmd\g`it.exe ``), também entre aspas simples (`` & 'g`it' ``, em que a crase é literal; lá o comando
  falharia de qualquer jeito). Vale para todo programa vigiado: `` g`h ``, `` Pit`WallHUD.exe ``,
  `` Sdk`Simulator.exe ``, `` p`owershell -c ``, `` dot`net run ``.
- **Continua liberado:** `` g`it status ``, `` g`it log ``, `` git log --format="%h`t%s" ``, `` Write-Host "a`tb" `` e
  `` po`wershell -File tools\qa\ensure-bom.ps1 ``.
- **Sai de graça:** `` g`it.cmd push … `` (a crase e o `.cmd` juntos). O `git.exe.` e o `& "git " push` não saem com
  a crase e continuam registrados.

### 1b. A crase do PowerShell nos argumentos (pedido do Orquestrador, antes da revisão)

O primeiro commit cobria só o nome do programa, e a nota registrava o furo mais grave que sobrava:
`` git push origin `+main `` e `` git pu`sh origin +main `` passavam, na `main` e na branch, e são um force-push direto.

- **A mesma segunda passada, só na ferramenta PowerShell.** Ela também roda quando algum argumento tem crase solta
  (`` `+main ``, `` pu`sh ``, `` `-`-force ``) ou crase dentro de aspas duplas (`args_have_backtick`). Nela, a crase sai
  dos argumentos soltos e dos textos entre aspas duplas, onde é escape: `` "`+main" `` é o `+main`. Entre aspas
  simples ela é literal e fica: o `strip_quotes` passou a guardar o tipo de aspa de cada texto (`QT`). O texto volta
  ao que era depois da passada, junto com o resto do estado.
- **O que sai a mais:** `` git push origin `+main ``, `` git pu`sh … ``, `` git push `-`-force ``, `` gh pr me`rge 1 ``,
  `` git push origin "`+main" ``, `` git re`set --hard ``, `` git branch -`D ``, `` gh release cr`eate ``,
  `` powershell -c "git push origin `+main" ``, `` cmd /c git push origin `+main ``,
  `` dotnet run --project src/PitWall.`App `` e `` Get-Content "…\Documentos\Pit`WallHUD\settings.json" ``. O
  `` git push origin +m`ain `` já era negado na `main` (o refspec começa com `+`).
- **Continua liberado:** `` git log --format="%h`t%s" `` (a crase vira tab, e o argumento é de leitura), o mesmo
  entre aspas simples, `` Write-Output "a`nb" ``, `` Write-Host "Linha 1`nLinha 2" ``, `` Get-Content 'C:\tmp\a`b\x.txt' ``,
  `` g`it status ``, `` git status `-s ``, `` git log -1 --grep "Usa `$x" ``, `` git diff main `-- src `` e
  `` git push origin '`+main' `` (entre aspas simples, o refspec é `` `+main `` e não força nada).
- **A conferência no PowerShell não rodou:** o comando que mostraria o `` "`+main" `` na tela foi barrado pelo hook
  ("nome montado" no `("…".Contains(…))`, o mesmo tipo de falso positivo da lista). Vale a regra documentada do
  PowerShell (`about_Special_Characters`): entre aspas duplas, a crase antes de um caractere sem sentido especial só
  o escapa. Mesmo que não fosse assim, negar é o lado fechado.

### 2. O `.cmd` e o `.bat` com o nome de um programa vigiado

`git.cmd push origin +main` e `C:\Git\cmd\GIT.BAT push origin +main` passavam. Na terceira revisão de hoje, o corte
de `.cmd`/`.bat` no `prog_name` fazia o roteiro herdar as isenções do programa de verdade, e saiu na sexta.

- **A mesma segunda passada.** Nela o nome perde o `.cmd` e o `.bat` (depois do `.exe`), nas duas ferramentas. Na
  primeira passada, o `git.cmd` continua sendo outro programa, como na `main`.
- **Por que nenhuma isenção vale para o `.cmd`:** o veredito é o mais fechado das duas passadas. A primeira é igual à
  da `main`, e a segunda só sai com `exit 2` (nega) ou com o `ask` (pergunta), nunca libera. O estado que ela mexe
  volta ao que era depois dela (`state_save`/`state_restore`: `ENVV`, `EFFECTIVE_BRANCH`, `CWD_HINT`, `HEREDOC_SEEN`,
  `SUBS` e o `SEG_*`). O `SECRET_SEEN`, o `TOUCHER_SEEN` e o `ASK_REASON` ficam, porque só negam mais. Além disso,
  dentro da segunda passada, cada regra que libera pelo nome foi desligada ou passou a usar o nome da primeira:

  | Isenção pelo nome | Onde | Na segunda passada | Caso na bateria |
  |---|---|---|---|
  | `dotnet`, `licensetool` e `fakesupportserver` recebem o caminho da chave sem marcar o `SECRET_SEEN` | `check_segment_once` | usa o nome da primeira passada (`progr`) | `licensetool.cmd …\license-private.key; type out.txt` (as duas ferramentas), `dotnet.cmd`, `fakesupportserver.bat`, `` licens`etool `` |
  | leitura de `logs\` na pasta de dados real pelos leitores (`is_reader`) | `check_segment_once` | usa `progr` | `more.cmd …\logs\x.log`, `` m`ore `` |
  | `cd`, `pushd`, `set-location`, `sl`, `chdir` definem o `CWD_HINT` do `dotnet run` | `check_segment_once` | não define; o estado volta | `cd.cmd foo && dotnet run` e `pushd.bat foo; dotnet watch` (perguntam), `` c`d foo; dotnet run `` |
  | `git switch`/`checkout` definem o `EFFECTIVE_BRANCH` do commit e do merge seguintes | `check_git` | não define; o estado volta | `git.cmd switch -c x && git commit -m y` e `` g`it switch -c x; git commit … `` (negados na `main`) |
  | `command -v`/`-V` não executa nada (`RUNNER_DONE`) | `strip_runners` | não vale | `command.cmd -v git push origin +main` |
  | `timeout /t` do Windows não executa nada | `strip_runners` | não vale (o token é a duração) | (ver os limites) |
  | as variáveis do `env` fazem o `check_app_env` perguntar em vez de negar | `strip_runners` | não entram no `ENVV` | `env.cmd PITWALL_DATA_DIR=… PitWallHUD.exe --debug` |
  | heredoc com um interpretador que roda um arquivo de roteiro (`runs_script_file`) | `check_segment_once` | não vale: o interpretador com heredoc é negado | `grep x <<'FIM' … bash.cmd tools/x.sh` (e `bash tools/x.sh` continua liberado) |

  As outras regras que liberam não olham o nome do programa: o roteiro `.ps1` liberado (`ensure-bom.ps1`,
  `check-split.ps1`) olha o caminho do primeiro token, a lista entre aspas (`quoted_list`) olha os tokens, e as do
  `git`, do `gh`, do `rm` em pasta temporária e do ambiente de teste olham os argumentos. O `.cmd` só chega a elas na
  segunda passada, que não desfaz nenhuma negação da primeira.
- **O que sai a mais:** `git.cmd`/`GIT.BAT push`, `& "C:\Program Files\Git\cmd\git.cmd" push`, `& 'git.cmd' push`,
  `gh.cmd pr merge`, `Start-Process git.cmd …`, `powershell.cmd -c`, `pwsh.bat -enc`, `cmd.bat /c`, `bash.cmd -c`,
  `bash.cmd <<'X'`, `dotnet.cmd run --project src/PitWall.App`, `pitwallhud.cmd`, `sdksimulator.bat`, `cat.cmd .env`,
  `cp.cmd x .git/pitwall-guard.sh`, `env.cmd git push`, `env.cmd -S "git push …"`, `nohup git.cmd push`,
  `timeout 5 git.cmd push`, `timeout.cmd 5 git push`, `xargs git.cmd push`, `xargs.cmd git push`, `Start-Process
  "C:\x\PitWall HUD.lnk.cmd"`, e `rm.cmd -rf C:\x` pergunta.
- **Continua liberado:** `git.cmd status`, `git.cmd log`, `git.cmd diff main`, `command -v git` e
  `licensetool.cmd issue --private …\license-private.key --out C:\tmp\x` (sem leitor depois, como na `main`).

### 3. Pipe para um interpretador

`echo "git push origin +main" | bash`, `| sh`, `| powershell -`, `| powershell -Command -`, `| pwsh -nop -` e, pela
ferramenta PowerShell, `"git push origin +main" | powershell -` passavam: o hook conferia o heredoc, mas não o texto
que chega pelo pipe.

- **A marca do pipe.** O `analyze` troca o `|` por uma quebra de linha seguida de uma marca, e o comando seguinte leva
  o anterior (o lado esquerdo). Sem nada na linha da marca (`echo x |` e o `bash` na linha de baixo, ou `| (bash)`),
  a marca passa para o comando seguinte.
- **Quem lê a entrada (`pipe_reads_stdin`):** `bash`/`sh`/`zsh`/`dash`/`ksh` sem `-c` e sem arquivo (também `-s`,
  `-`, `/dev/stdin`); `source /dev/stdin` e `. /dev/stdin`; `powershell`/`pwsh` sem comando, com `-`, `-Command -` ou
  `-File -` (as opções lidas pelo `ps_opt_kind`); `cmd` sem `/c` (o `/k` também lê); `iex` e `Invoke-Expression` sem
  argumentos. Os corredores (`env`, `nohup`…) saem antes, como nos outros comandos. Com o `xargs`, a entrada vira
  argumento, e o pipe não conta (ver os limites).
- **O lado esquerdo literal (`pipe_left_text`):** `echo`, `Write-Output`, `write`, `Write-Host` (sem as opções),
  `printf` com um argumento e sem `%`, e um texto entre aspas sozinho ou uma lista de textos (PowerShell). O texto é
  conferido como comando nos dois jeitos: junto com espaço (o `echo` do bash) e um por linha (o `Write-Output`), e o
  `\n` vira quebra de linha. Com `$` ou crase no texto, ou com outro programa (`cat arquivo`, `Get-Content`, `curl`,
  `ls`), ou com o lado esquerdo terminando em `)` ou `}`, pergunta.
- **O estado:** o texto do pipe é conferido com o estado guardado e devolvido, como na segunda passada.
  `echo "git switch -c x" | bash; git commit -m y` continua negado na `main` da bateria, e
  `echo "cd foo" | bash; dotnet run` continua perguntando.
- **Continua liberado:** `echo "git status" | bash`, `echo "x" | bash x.sh`, `| bash -c "cat"`,
  `| powershell -NoProfile -Command "Get-Date"`, `| powershell -File tools\qa\ensure-bom.ps1`, `| cmd /c more`,
  `git log | head`, `git status | cat`, `dotnet test | Select-String "Passed"`.

### 1c. O refspec com aspas ou escape no meio (pedido do Orquestrador)

`git push origin etapa/x:"main"` passava, na `main` e na branch, pelas duas ferramentas: o `check_git` só abria o token
que é inteiro entre aspas (`expand`), e o destino ficava `QSTR0`, não `main`.

- **A correção:** cada refspec do `push` é conferido duas vezes. A primeira é como na `main`. Na segunda, o texto é
  montado do token cru com o `expand_inline`, e a `\` (o escape do bash) sai. A segunda conferência só nega. Pela
  ferramenta PowerShell, a crase já sai na segunda passada (`` etapa/x:`main `` já era negado pelo item 1b).
- **O que sai a mais:** `etapa/x:"main"`, `etapa/x:'main'`, `etapa/x:ma"in"`, `etapa/x:refs/heads/"main"`,
  `etapa/x:"refs/heads/main"`, `etapa/x:ma\in`, `etapa/x:"master"`, `"etapa/x":"main"`, `` etapa/x:"`main" ``,
  `` etapa/x:"m`ain" ``, `"+"etapa/x` (forçado), `":"etapa/x` (apaga), também com `--dry-run`, com `git -C .` e com o
  `&` do PowerShell. `"etapa/x:main"` e `+etapa/x:"main"` já eram negados na `main`.
- **Continua liberado:** `git push origin etapa/x`, `git push -u origin etapa/x` (também com o nome entre aspas),
  `git push origin etapa/x:"etapa/x"`, `git push origin "main"`, `HEAD:"main"` e `main:"main"` estando na `main`, e
  `` etapa/x:'`main' `` no PowerShell (entre aspas simples, a crase é literal).

### 1d. Argumentos do git e do gh com aspas (pedido do Orquestrador; completado na revisão)

O remoto `git push pub"lico" main` passava, e era o mesmo mecanismo do refspec: o `check_git` e o `check_gh` abrem só o
token que é inteiro entre aspas (`expand`), e o token com aspas no meio fica com o `QSTRn`. No `587f66c` a segunda
conferência rodava só quando o token tinha aspas no meio; a revisão mostrou que o token inteiro entre aspas também
escapava, porque o subcomando e as opções do git são lidos crus (`git "push" origin +main`, `git branch "-D" x`,
`git push origin main "--force"`, `git "-C" . push …`, na `main` e na branch). Agora ela roda para qualquer token com
aspas ou escape (ver "A revisão", abaixo).

- **A correção (`inline_recheck`):** depois do `check_git` ou do `check_gh` da `main`, se algum token tem aspas (ou,
  pela ferramenta Bash, a `\` do escape), cada argumento é montado do token cru com o `expand_inline`, e o mesmo
  `check_git`/`check_gh` roda de novo com os argumentos montados. A segunda conferência só nega (eles não perguntam), e
  o estado que ela mexe (a branch do `git switch`) volta ao que era. Vale para o remoto e a URL, os refspecs, as
  opções (`--fo"rce"`, `-"f"`, `-"D"`), o subcomando (`re"set"`, `mer"ge"`, `cl"ean"`), o `-C`, o `-c`, o
  `--git-dir`, e para o `gh` (`pr me"rge"`, `release cr"eate"`, `-R Guid"cruz/pitwall-hud"`, `api -X POST
  repos/Guid"cruz/…"`).
- **O repositório público:** o hook o reconhece pela URL (`PUBLIC_REPO_RE`), escrita no comando ou devolvida pelo
  `git remote get-url <nome>`. O repositório de trabalho só tem o `origin`; a bateria cria o remoto `publico`, e é com
  ele que os casos foram escritos (`git push pub"lico" main`, também pelo PowerShell). `git push "publico" main` já era
  negado na `main`.
- **Continua liberado:** `git log --format="%h %s"`, `git log --author="Gui"lherme`, `git branch -"a"`,
  `git push -u origin etapa/"x"`, `gh pr list --search "is:"open`, `gh api repos/Guid"cruz/pitwall-hud"/releases`
  (leitura), `git add src\PitWall.App\x.cs` e `git diff main -- "src/PitWall.App"/x.cs`.

**Depois do item 1d, a etapa parou de fechar furos novos** (pedido do Orquestrador): o que aparecer vai para os
limites.

### A revisão do `587f66c`: a marca do pipe e o token inteiro entre aspas

- **A marca do pipe (BLOQUEIA):** a marca era o texto `__PITWALL_PIPE__`, e a primeira passada a pulava na leitura das
  atribuições. Escrita no próprio comando, `__PITWALL_PIPE__ PITWALL_SDK_SUFFIX=-sim; SdkSimulator.exe` passava de
  negado para liberado, e a forma com o `PitWallHUD.exe` passava a perguntar. Agora a marca é o caractere de controle
  `0x02`, que não chega no comando: o JSON não traz caractere de controle cru (o Claude Code o escreve como `\u0002`),
  e a leitura do JSON não decodifica o `\u`. Conferido: com `\u0002` no JSON, o hook vê o texto `\u0002`, e
  `\u0002 PITWALL_SDK_SUFFIX=-sim; SdkSimulator.exe` continua negado. Mesmo assim, o `analyze` nega todo comando que
  já traga a marca. As três formas do revisor voltaram a ser negadas, como na `main`.
- **O token inteiro entre aspas (DEVE):** o `inline_recheck` compara o argumento montado com o token cru, e não com o
  `expand`. Passam a ser negados: `git "push" origin +main`, `git 'push' origin +main` (também pelo PowerShell),
  `git "reset" --hard`, `git "branch" -D x`, `git branch "-D" x`, `git push origin main "--force"`,
  `git push origin main "-f"` e `git "-C" . push origin +main`. Continuam liberados: `git "log" -1`, `git "status"`,
  `git "push" origin main`, `git log --format="%h %s" -- "src"`, `git log --grep "--force"`, `git tag -l "v*"`,
  `gh pr create --title "Hook" --body "Fecha o -f e o --force"` e, numa branch de trabalho,
  `git commit -m "-f não"`.
- **A decisão do item 4** entrou no `docs/decisoes.md`.

## O item 4 (o JSON entre aspas depois de um parâmetro): fica como na `main`

**Decisão do Guilherme (2026-11-15):** manter como na `main`. O falso positivo continua registrado (ver os limites), e o
README já traz o jeito de contornar.

O comando do relato, pela ferramenta PowerShell:
`powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\map-shot.ps1 -MapJson '"view": "NextTurns", "shape":
"Round"' -Wait 90`, barrado com "nome de programa montado com aspas (QSTR0:)".

- **De onde vem:** é o falso positivo do `-File` que ficou como na `main` na nota anterior. Depois do `-File x.ps1`, o
  laço pula o `-MapJson` (não é opção do PowerShell) e confere o primeiro argumento solto como comando implícito. O
  texto `"view": "NextTurns", …` vira o comando, e o primeiro token dele (`QSTR0:`) é o "nome montado".
- **Por que parou:** qualquer correção solta algo que a `main` nega, a começar pelo próprio comando do relato
  (`deny` na `main`, `ask` com a correção, por causa do `map-shot.ps1`). Pela regra da etapa, o item parou.
- **A correção mais estreita, testada e desfeita (proposta, não implementada):** no laço do `-File`, quando o argumento
  solto é um texto entre aspas logo depois de um `-Parametro`, conferir o mesmo texto da `main` aceitando só o `QSTRn:`
  sozinho como primeiro token (no bash o nome seria `view:`, e no PowerShell `"view":` é erro de sintaxe), e seguir o
  laço depois do valor (o que vem depois é conferido de novo, como na `main`). Contra a `main`, ela soltava só isto:
  - o comando do relato (pelas duas ferramentas): de `deny` para `ask`;
  - com `ensure-bom.ps1` no lugar do roteiro, de `deny` para `allow`: `-MapJson '"view": "NextTurns"'`,
    `-Json '{"view": "NextTurns", "shape": "Round"}'`, `-Json '[{"a": 1}, {"b": 2}]'`, o mesmo pelo `pwsh`,
    `-Foo '"git": push origin +main'` e `-Foo '"x": "C:\…\PitWallHUD-dev\license-private.key"'`.

  Os dois últimos são texto entregue ao roteiro e não rodam (o PowerShell passa tudo o que vem depois do `-File` ao
  roteiro), mas são liberações do que a `main` nega. Continuavam negados: `-Foo "git push origin +main"`,
  `-Foo '"x": 1; git push …'`, `-Foo '"x": 1 | git push …'`, `-Foo '"x": 1' -Bar "git push …"`, o `&` depois, a pasta
  real dentro do texto, `-Foo '"git":push …'` e `-Foo '"C":/Git/cmd/git.exe push …'`, sem espaço, e
  `-Json '{"view":"NextTurns"}'`. A decisão foi não aceitar essas liberações.

## Limites registrados

Conferidos na branch e na `main` em 2026-11-15; onde o resultado difere, o item diz. Ficam assim pelo modelo de
ameaça.

- O falso positivo do `-File`: `powershell -File x.ps1 … "<pasta>\PitWallHUD"` é negado como o app, e
  `powershell -File tools\qa\x.ps1 -Command "…"` confere o `-Command` como comando. Também o JSON entre aspas depois de
  um parâmetro (o item 4, acima), que fica como na `main` por decisão do Guilherme de 2026-11-15; o README traz o
  jeito de contornar.
- O `&` simples no bash em geral: `git status & git push origin +main` passa, e o `&` colado no começo do comando
  seguinte (`ensure-bom.ps1 &git push …`, `ensure-bom.ps1 2>&1&git push …`).
- `powershell /c "…"`: o `powershell.exe` 5.1 aceita opções com `/`, e o hook só conhece o `-`.
- `-psc x` e `-conf x`: o `x` vira o comando implícito, e o resto vira argumento dele.
- `-File:caminho` e `-Command:texto` com dois-pontos: o token fica sozinho e cai no `-*`.
- O `iex (…)` com parênteses e sem vírgula: `iex ('git push origin +main')`.
- A crase de substituição de comando no bash (`` echo `git push origin +main` ``).
- A crase do PowerShell nos argumentos foi fechada no item 1b. Sobra a crase dupla (`` `` ``), que é uma crase
  literal: a segunda passada tira as duas, o que só nega mais.
- O refspec (item 1c) e o resto dos argumentos do git e do gh com aspas no meio (item 1d), como o remoto
  `git push pub"lico" main`, foram fechados. Os outros programas (`dotnet`, `Start-Process`, `curl`…) continuam abrindo
  só o token inteiro entre aspas.
- A lista sem espaço depois da vírgula usada como argumentos de um método:
  `[Diagnostics.Process]::Start("git","push origin +main")` (e com espaço antes da vírgula).
- As opções do `powershell` 5.1 que levam valor seguidas de outra opção (`powershell -o -enc X`): a `main` negava; a
  branch dos falsos positivos libera, e o `X` não é executado como código codificado.
- `powershell -in text -enc ZwBp…`: no 5.1, `-in` é o `-InputFormat`, e o hook libera (proposta na nota anterior).
- **Já valem na `main` (conferidos nas duas em 2026-11-15):**
  - `conhost git push origin +main`, pelas duas ferramentas;
  - `python3.12 -c x` e `pythonw -c x` com heredoc: o `is_interpreter` só conhece `python`, `python3` e `py`;
  - `git.exe. push …` e `& "git " push …`: o ponto e o espaço no fim do nome (não saem com a crase);
  - **novo:** `git.exe.cmd push …`: a segunda passada tira o `.cmd` depois do `.exe`, e sobra `git.exe`;
  - **novo:** `timeout.cmd /t 5 git push …`: na segunda passada, o `/t` é a duração, e o `5` vira o programa;
  - **novo, pipe:** `python`, `node`, `perl`, `ruby` e `wsl` lendo a entrada (`echo "…" | python`, `| wsl`) e o
    `xargs bash` (`echo "-c 'git push …'" | xargs bash`), em que a entrada vira argumento;
  - **novo:** `bash -x -c "git push origin +main"`: o `-c` só é conferido quando é a primeira opção.
- **Novo, falso positivo:** `cp .claude/hooks/guard.sh <destino>` é negado como "mexer nas travas" (o `cp` escreve, e
  o arquivo das travas é argumento, mesmo como origem). Barrou a cópia do hook para o comparador nesta etapa; o
  comparador passou a ler o hook no lugar. Fica assim: copiar a trava é raro, e o lado fechado é o certo.
- **Da revisão do `587f66c`, registrados sem fechar (todos passam na branch e na `main`):**
  - `cmd /r git push origin +main`, pelas duas ferramentas: o hook só conhece o `/c` e o `/k` do `cmd`;
  - a pasta de dados real por `..`: `cat "…\Documentos\PitWallHUD\logs\..\settings.json"` passa como leitura de
    `logs\` (escrever ali continua negado: `cp x "…\logs\..\settings.json"`);
  - `HEAD:main` depois de um `git switch` mascarado (`` g`it switch etapa/x; git push origin HEAD:main ``,
    `git.cmd switch etapa/x && git push origin HEAD:main`): a segunda passada não muda a branch, e o `HEAD` é lido
    como a branch atual;
  - escapes no lado esquerdo do pipe: `printf 'git push origin \053main\n' | bash`, o `\x2b` e o `echo -e`.
    **Proposta:** tratar como não literal (perguntar) o texto em que sobra uma `\` depois de trocar o `\n`;
  - outros jeitos de executar a entrada: `| bash -c 'source /dev/stdin'`, `| % { iex $_ }` (PowerShell), `| fish` e
    `| busybox sh`;
  - `git.vbs`, `git.com` e as outras extensões do `PATHEXT` (a segunda passada só tira `.cmd` e `.bat`); o `git.ps1`
    pergunta, como qualquer `.ps1`.
- Fora do escopo: `cd <pasta>\PitWallHUD` seguido de `dotnet run` sem `--project` é tratado como o app.

## Bateria

`"C:/Program Files/Git/bin/bash.exe" .claude/hooks/test-guard.sh <hook>`. A seção v13 tem 143 casos novos (item 1: 17;
item 1b: 12; item 1c: 18; item 1d: 25 e mais 13 da revisão; item 2: 21; item 3: 33, com os dois de estado; a marca
do pipe: 4), com `deny` ou `ask` para os furos e `allow` para os comandos de leitura parecidos.

| Hook conferido | Passam | Falham | O que falha |
|---|---|---|---|
| `main` (`7125192`) | 649 | 84 | os 84 casos novos que negam ou perguntam a mais (os furos dos itens 1 a 3, 1b, 1c e 1d); as quatro formas da marca do pipe a `main` já nega |
| item 1d (`587f66c`) | 721 | 12 | os 9 do token inteiro entre aspas e as 3 formas de `__PITWALL_PIPE__` que a revisão achou |
| esta branch | 733 | 0 | |

Com as baterias de antes: o hook do item 1c (`3bf7508`) passava 704 de 716 (falhava nos 12 negados do 1d), o do item 1b
(`3a0f0c4`), 682 de 691, e o dos itens 1 a 3 (`2219c53`), 667 de 673.

## Comparação com a `main`

O comparador das revisões de hoje (`rev3-cmp-nl.sh`), com o hook da `main` extraído por `git show
main:.claude/hooks/guard.sh`, rodou com todas as sondas antigas (`rev-probes-all`, `rev3-p1..p3`, `rev4-p1..p3`,
`rev5-p1..p2`, `rev6-p1` e `rev7-p1..p2`: 407 sondas) e sete arquivos novos (133 sondas dos itens 1 a 3, 27 do
item 4, 62 de estado e combinações, 16 dos limites, 37 da crase nos argumentos, 2 e 39 do refspec com aspas, 56 da
família do git e do gh e 37 da revisão), mais as duas do revisor do `587f66c` (`rv8-p1`, 86, e `rv8-p2`, 15). Sem
repetição, 216 sondas diferem: 192 passam de `allow` para `deny`, 23 de `allow` para `ask` e 1 de `ask` para `deny`
(`echo "…" | powershell -File -`). O item 1b acrescentou 12, o 1c, 19, e o 1d, 21; a revisão, 43 (as do token
inteiro entre aspas e as sondas do revisor que já negavam ou perguntavam a mais), todas para o lado fechado, e
nenhuma das de antes mudou. O repositório temporário do comparador só tem o remoto `origin`:
lá, `git push pub"lico" main` e `git push "publico" main` dão o mesmo nas duas (não há remoto público com esse nome); a
bateria, que cria o remoto `publico`, nega os dois. **Nenhuma passa a liberar o que a `main` nega ou pergunta.** As sondas do item 4 são iguais nas duas, porque a
correção foi desfeita.

O hook barrou dois comandos desta etapa, e nenhum foi refeito por outro caminho: o `cp` do `guard.sh` para o
scratchpad (ver os limites) e, no item 1b, um heredoc no mesmo comando que o `bash` do comparador (o caminho do
roteiro tem variável). As sondas passaram a ser gravadas pela ferramenta Write, e o comparador roda num comando
separado, como a mensagem do hook pede.
