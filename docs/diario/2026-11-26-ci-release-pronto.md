# Release e format só no PR pronto (2026-11-26)

_Andamento (2026-11-26)_

Continuação da L.33 ([nota](2026-11-26-l33-ci.md)), o workflow de build e testes nos PRs, já na `main` (`7c95461`).
Aprovada pelo Guilherme em 26/11 ("recomendados" para a decisão da cota e "pode começar"), caminho completo. Branch
`etapa/ci-release-pronto`, criada da `main` em `7c95461`, no worktree `C:\Users\guidc\pw-wt\ci-release-pronto`. Nada
foi aberto na tela, nenhum roteiro de `tools/qa` rodou, nenhuma chave foi lida, nada foi criado no GitHub. A rede só
foi usada para ler, com o `gh`: os tempos da run 45913490291, as etiquetas do repositório e o último commit do PR #56
(para conferir os comandos de `docs/10`).

## Por quê

Cada execução completa levava cerca de 7 min, e o Windows conta 2× na cota: 14 min dos 2.000 grátis do mês. Com 3 a 4
execuções por PR, no ritmo do último mês (55 PRs), eram 2.310 a 3.080 min. A L.33 deixou o próximo ajuste para o
Guilherme decidir; ele escolheu o Release só quando o PR estiver pronto para o merge e, depois da primeira versão
desta etapa, o format também e a etiqueta só no fim (abaixo).

## As decisões do Guilherme (26/11)

1. **"recomendados":** o Release (build com `-warnaserror` e testes) só com a etiqueta `pronto` no PR, ou na execução
   manual (`workflow_dispatch`). Com a etiqueta já posta, os commits seguintes também rodam o Release: o último
   commit fica com o check completo. O Orquestrador espera o check verde, completo, no último commit. A exceção
   "workflow sem minutos" continua.
2. **"Recomendado", depois da primeira versão:** o `dotnet format --verify-no-changes` também só com a etiqueta ou à
   mão, como o Release. Ele custava 1 min 23 s por execução, quase tanto quanto os testes Debug, e no meio do PR
   continua coberto pelos agentes: o `testador` roda o `dotnet format --verify-no-changes --include <arquivos do
   diff>` em toda etapa (`.claude/agents/testador.md` › O que conferir, item 2), e o desenvolvedor também, antes de
   entregar. O workflow roda o format na solução inteira, no check completo.
3. **"Ok" para a recomendada, na revisão 1:** a etiqueta entra **só no fim**, quando o Orquestrador vai chamar o
   Guilherme para o merge: depois da tela e do commit dela na nota, no último commit do PR. A abertura do PR e os
   commits do meio (o commit da tela na nota, as correções) rodam só Debug. Um commit depois da etiqueta: o
   Orquestrador a tira antes do push (`gh pr edit <n> --remove-label pronto`), confere os portões que voltarem e a
   põe de novo quando o PR estiver pronto; cada mudança de etiqueta é um comando, com a pergunta avisada antes. Sai o
   `gh pr create --label pronto` da primeira versão: pelo `/etapa`, o PR nasce com os vereditos, e com a etiqueta já
   na abertura todo commit do PR rodaria completo, sem economia nenhuma (BLOQUEIA 1 da revisão 1).

Fica assim: **a cada commit do PR**, restore, build Debug com `-warnaserror` e testes Debug; **com a etiqueta, só no
fim, ou à mão**, mais o build Release com `-warnaserror`, os testes Release e o format.

## O que mudou

- **`.github/workflows/build-test.yml`:**
  - `pull_request` com `types: [opened, synchronize, reopened, labeled]`.
  - No job, `if: github.event.action != 'labeled' || github.event.label.name == 'pronto'`: outra etiqueta dispara o
    evento, mas o job é pulado e não gasta minutos.
  - Os passos "Build Release", "Testes Release" e "dotnet format" com `if: github.event_name == 'workflow_dispatch' ||
    contains(github.event.pull_request.labels.*.name, 'pronto')`. Sem função de estado no `if`, o GitHub põe o
    `success()` junto: com os testes Debug vermelhos, os três continuam sem rodar, como antes.
  - O nome do job (o do check) passa a ser uma expressão (abaixo).
  - O `concurrency` ganhou um sufixo só para a execução de outra etiqueta (abaixo).
  - O resto não mudou: os SHAs das ações, as permissões (`contents: read`), as variáveis, o `global.json`, o
    `timeout-minutes` e a ordem dos passos.
- **`.claude/skills/etapa/SKILL.md`** (exceção autorizada pelo Guilherme, só esse arquivo de `.claude/`), passos 7 e
  8: o PR nasce sem a etiqueta, e o check "(só Debug)" é conferido a cada commit; a tela, a corrida e o commit da
  tela na nota vão sem a etiqueta; a etiqueta `pronto` só no fim, logo depois do push do último commit, com o aviso da
  pergunta do `gh pr edit` antes; a conferência do check completo no último commit pelos comandos de `docs/10`, com
  o aviso da pergunta do `gh run view` (que não está na lista `allow` do `settings.json`: "vem a pergunta do `gh run
  view <id> --json …`; a resposta esperada é sim (só leitura do PR no privado)"); a etiqueta tirada antes do push de
  um commit depois dela; o merge só com o check completo verde; a exceção da cota continua.
- **`.github/pull_request_template.md`:** a linha "Workflow" diz "com Release e format (etiqueta `pronto`)", e o
  comentário de "Build e testes" explica o Debug a cada commit e o resto com a etiqueta.
- **`docs/10-testes-qualidade.md`** (Build e testes no GitHub): quando, o que roda, o nome do check, a etiqueta (com o
  comando que a cria) e a conferência do check completo, com os comandos e a saída esperada.
- **`docs/papeis.md`** (Portões depois do veredito), **`docs/decisoes.md`** (uma linha só, de 26/11, com as três decisões:
  o Release, o format e a etiqueta só no fim; ela substitui em parte as de 26/11 da L.33) e **`docs/roadmap.md`** (uma
  linha logo abaixo da L.33).
- `src/` não mudou. Em `tests/`, o `SessionInfoCacheTests.cs`, pelo teste instável que o CI achou no PR #57, e o
  `RepositoryRulesTests.cs` e o `ThirdPartyNoticesTests.cs`, pelo `_wpftmp.csproj` achado aqui ("O CI achou outro
  teste instável", abaixo).

## As escolhas

- **O nome do check muda com o check completo.** "Build e testes (completo: Debug, Release e format)" quando o
  Release e o format rodam (a etiqueta `pronto` ou à mão) e "Build e testes (só Debug)" nos outros commits. Na
  primeira versão, só com o Release, era "(Debug e Release)"; com o format junto, o nome diz os três. Com um nome
  fixo, o `gh pr checks` diria "pass" nos dois casos, e só o `gh run view` mostraria o que rodou. Com o nome na
  expressão, o `gh pr checks` continua dizendo se passou e já mostra qual dos dois passou. No commit em que a
  etiqueta entrou, ele pode listar os dois: o "(só Debug)" cancelado e o "(completo: …)". O check não é exigido pelo
  GitHub (o plano grátis não deixa), então o nome que muda não quebra regra de proteção nenhuma.
- **A expressão do nome** é `(dispatch ou etiqueta pronto no PR) e (não é labeled, ou é a pronto)`. A segunda metade
  é para a execução pulada de outra etiqueta: num PR que já tem a `pronto`, posta a etiqueta `bug`, o job pulado
  ficaria com o nome "(completo: …)" e conclusão `skipped`, e poderia encobrir no `gh pr checks` o check completo do
  mesmo commit, com o mesmo nome (a conferir no PR, item 4 de "Falta conferir"). Com a segunda metade, ele fica
  "(só Debug)". **Conferido no PR #57:** o GitHub não avalia o nome de um job pulado. A execução da etiqueta
  `documentation` (run 45927703881) aparece com o texto cru da expressão, como `skipped`, e não encobre nem cancela o
  check completo. A segunda metade não faz diferença (ela só muda o nome justo do job pulado); ficou, sem efeito, para
  não mexer no workflow depois do veredito (proposta 3, abaixo).
- **O `concurrency` e o `labeled`.** O grupo continua `<workflow>-<ref>`, e o ref do `pull_request` é o
  `refs/pull/<n>/merge`. Conferido caso a caso:
  - commit novo no PR: cancela a execução do commit anterior, como antes;
  - a etiqueta `pronto` posta logo depois do push: a execução dela cancela a só Debug do mesmo commit, que a completa
    repete (é o que se quer: só ela conta);
  - commit novo com a etiqueta posta: cancela a completa do anterior e roda outra completa;
  - **outra etiqueta**: o `concurrency` é do workflow, então a execução entra no grupo **antes** do `if` do job. No
    mesmo grupo, ela cancelaria a execução de verdade que estivesse rodando e terminaria com o job pulado: o PR ficaria
    sem check. Por isso o grupo ganha o sufixo `-etiqueta-<run_id>` só nesse caso. A execução fica num grupo só dela,
    não cancela nada e termina pulada, sem gastar minutos;
  - `workflow_dispatch`: o `github.event.action` vem vazio, e o grupo é o da branch, como antes.
- **A etiqueta junto com o push do último commit.** Posta depois de a execução só Debug terminar, ela roda uma
  execução completa a mais no mesmo commit (conta abaixo). Por isso o `/etapa` manda pôr a etiqueta logo depois do
  push do último commit, no fim, e nunca na abertura do PR.
- **Tirar a etiqueta não dispara nada:** o `unlabeled` não está nos `types`. O commit empurrado sem ela roda só
  Debug, e pôr a etiqueta de novo roda o completo nesse commit.
- **À mão.** O `workflow_dispatch` roda tudo, com o Release e o format. Quem o dispara é o Guilherme, pelo botão "Run
  workflow" na aba Actions: o `gh workflow run` é negado aos agentes pelo `settings.json` e pelo hook.
- **A etiqueta no repositório** é do Orquestrador: `gh label create pronto --repo Guidcruz/pitwall-src --color 0E8A16
  --description "Pronto para o merge: o workflow roda também o Release e o format"` (em `docs/10`). Hoje o
  repositório só tem as etiquetas padrão do GitHub (`bug`, `documentation`…), sem a `pronto`. O `gh pr edit`, o
  `gh label create` e o `gh run view` não estão nas listas do `settings.json`, então a pergunta que aparece é a de
  permissão de sempre, e o `/etapa` manda avisá-la antes: para o `gh run view`, "vem a pergunta do `gh run view <id>
  --json …`; a resposta esperada é sim (só leitura do PR no privado)". O `gh pr view` e o `gh run list` estão na lista
  `allow` e não perguntam.
- **A conferência** do `docs/10` lista os três passos ("Build Release", "Testes Release" e "dotnet format"); conferida
  contra a run 45913490291, em que os três saem `success`. O hash vem de um `gh pr view <n> --json headRefOid --jq
  .headRefOid` sozinho e é colado nos comandos seguintes, sem o `SHA=$(…)` da primeira versão (revisão 1).

## Tempo e minutos

Na run 45913490291 (PR #56, no `88c75e5`), o job levou **6 min 36 s**. Os passos que agora só rodam com a etiqueta:
"Build Release" 22 s, "Testes Release" 1 min 24 s e "dotnet format" 1 min 23 s, **3 min 9 s** ao todo. Sem eles, a
execução fica em cerca de **3 min 27 s**: preparar o job, o checkout e o .NET (cerca de 45 s), o restore (13 s), o
build Debug (52 s) e os testes Debug (1 min 31 s).

O GitHub cobra cada job arredondado para cima, ao minuto, e o Windows conta 2×:

| Execução | Tempo | Cobrado | Da cota |
|---|---|---|---|
| Completa (Debug, Release e format) | 6 min 36 s | 7 min | 14 min |
| Só Debug | ~3 min 30 s | 4 min | 8 min |
| Só Debug cancelada pela etiqueta | até ~1 min | 0 a 1 min | 0 a 2 min |

O "só Debug" tem uns 30 s de folga antes da virada de 4 para 5 min. Num runner mais lento, vira 5 min cobrados e 10
da cota.

**Por PR**, com a etiqueta só no fim, junto do push do último commit: cada execução antes dela é só Debug (8), e a
do último commit é a completa (14). A só Debug do último commit, cancelada pela etiqueta, soma de 0 a 2 min, fora das
contas abaixo.

| PR | Execuções | Antes (todas completas) | Agora |
|---|---|---|---|
| Etapa típica: a abertura e o commit da tela na nota | 2 | 28 min | 8 + 14 = **22 min** |
| Com uma rodada de correção no meio | 3 | 42 min | 8 + 8 + 14 = **30 min** |
| Com duas rodadas | 4 | 56 min | 8 × 3 + 14 = **38 min** |

**Por mês**, no ritmo do último mês (55 PRs), sem saber quantos PRs vêm com correção no meio:

| Execuções por PR | Antes | Agora | Mais as só Debug canceladas |
|---|---|---|---|
| 2 | 1.540 min | **1.210 min** | até 110 min |
| 3 | 2.310 min | **1.650 min** | até 110 min |
| 4 | 3.080 min | **2.090 min** | até 110 min |

Ou seja, de **1.210 a 2.090 min** (até 2.200 com as canceladas), contra 1.540 a 3.080 antes. O que o processo dá é
isso, não mais: no ritmo da reta final, com 4 execuções por PR, ainda passa dos 2.000, e a conta da L.33 contava 3 a 4
execuções por PR. O que pesa:
- **Um commit depois da etiqueta:** a etiqueta sai antes do push, o commit roda só Debug (8) enquanto os portões que
  voltarem são conferidos, e ela volta, com o completo (14) nesse commit: **22 min**, fora os 14 da completa do commit
  anterior, que já foram. Se ele só precisar da conferência do Orquestrador e a etiqueta voltar logo depois do push, a
  só Debug é cancelada e fica em 14 (mais 0 a 2).
- **A etiqueta posta tarde,** depois de o só Debug do último commit terminar: os 8 dele mais os 14 da completa no
  mesmo commit. No PR típico, 8 + 8 + 14 = 30 min em vez de 22.
- **O "só Debug" perto da virada:** tem uns 30 s de folga antes de 5 min cobrados (10 da cota).

Nas versões anteriores desta etapa: só com o Release fora, o só Debug ficava em ~4 min 50 s (5 cobrados, 10 da cota);
com o format fora e a etiqueta já na abertura do PR, todo commit rodaria completo, e a economia não aparecia
(BLOQUEIA 1 da revisão 1).

## Testes

Antes do teste instável, só para garantir que nada mais mudou (`src/` e `tests/` ficaram iguais até ali): `dotnet build -warnaserror` com 0 avisos em
Debug e em Release; `dotnet test` verde nas duas, com os mesmos números da L.33 (2.256 em cada configuração); `dotnet
format --verify-no-changes` limpo na solução inteira. Depois da mudança do format, de novo o build Debug com
`-warnaserror` e o `dotnet test` em Debug (há testes que leem os docs e o workflow do repositório). O YAML foi lido
pelo parser (PyYAML): os quatro tipos do `pull_request`, o `if` do job, o nome, o grupo do `concurrency` e os `if` dos
três passos. Na primeira leitura com o nome novo, o parser recusou o arquivo ("mapping values are not allowed here"):
o ": " de "completo: Debug" virava uma chave do YAML. O valor do `name` foi para aspas duplas, e o parser leu o nome
inteiro. As expressões foram conferidas à mão, caso a caso (dispatch; aberto sem etiqueta; commit com a `pronto`;
a `pronto` posta; outra etiqueta com e sem a `pronto` no PR). Quem roda as expressões de verdade é o GitHub, no PR
(abaixo).

## No GitHub (PR #57, 26 e 27/11)

Três execuções no `6053baf`:
- **Run 45927166151, a abertura, só Debug:** verde, com "Build Release", "Testes Release" e "dotnet format" em
  `skipped` (item 1 de "Falta conferir"). O job levou **4 min 16 s**, mais que os ~3 min 30 s estimados: o preparo
  (até o build) 1 min 5 s, o build Debug 1 min 12 s e os testes Debug 1 min 55 s, todos mais lentos que na run
  45913490291 da L.33. São 5 min cobrados, **10 da cota, não 8** (abaixo).
- **Run 45927655475, a etiqueta `pronto`:** o check "Build e testes (completo: Debug, Release e format)" rodou o
  Release, mas falhou em "Testes Release" com um teste instável que não é desta etapa (seção seguinte); o format foi
  pulado, como manda o `success()` implícito. A etiqueta entrou às 02:19:37, depois de a só Debug terminar (02:18:56):
  foi o caso da etiqueta tarde, com uma execução completa a mais no mesmo commit.
- **Run 45927703881, a etiqueta `documentation`:** `skipped` em 1 s, sem gastar minutos, e **não cancelou** a completa,
  que seguiu rodando (o grupo próprio do `concurrency` funcionou). O nome do job pulado saiu com o texto cru da
  expressão (acima, em "A expressão do nome"). Isso responde à dúvida do NIT 1 do revisor: a execução de outra
  etiqueta é a `skipped` sem passos, e a conferência usa a anterior (`docs/10`).

**A conta com os 4 min 16 s:** se o só Debug ficar acima de 4 min, ele custa 10 da cota, e não 8. O PR de etapa
típico fica em 10 + 14 = **24 min** (antes 28); com uma correção, 10 + 10 + 14 = **34** (antes 42). No mês, no ritmo do
último (55 PRs): 1.320 (2 execuções por PR), 1.870 (3) e 2.420 (4), contra 1.540, 2.310 e 3.080 antes. Uma execução
só é pouco para saber qual dos dois vale: a tabela de "Tempo e minutos" fica como o melhor caso, e esta como o
provável enquanto os runners andarem assim.

## O CI achou outro teste instável (27/11)

- **O teste:** `SessionInfoCacheTests.Reset_drops_the_result_of_a_parse_already_running`, no Connectors.IRacing, na
  run 45927655475 ("Testes Release": 1 falha, 120 aprovados): "Expected held.Started.Wait(TimeSpan.FromSeconds(5)) to
  be True because o parse do jogo antigo começou, but found False".
- **Reproduzido aqui** com o `tools/qa/test-loop.ps1 -Project tests/PitWall.Connectors.IRacing.Tests -Runs 20 -Cpus 2
  -Burn 16 -Configuration Release`: **5 falhas em 20 rodadas**, sempre esse teste e a mesma mensagem (5 min 39 s).
- **A causa, só no teste.** O xUnit 2.9 roda cada teste síncrono numa thread do pool (conferido com uma sonda
  temporária, já apagada: `IsThreadPoolThread` verdadeiro, "`.NET TP Worker`", mínimo do pool 2 com 2 núcleos). O
  teste mandava o parse para um `Task.Run`, que também precisa de uma thread do pool, e esperava bloqueado, por 5 s,
  o parse começar. Com 2 núcleos vistos, as threads mínimas do pool ocupadas por testes que esperam bloqueados e a CPU
  cheia, o pool não cria thread nova a tempo, e o `Task.Run` não começa. É o mesmo mecanismo do teste instável da L.33
  (o `Task.Delay(...).ContinueWith` também esperava o pool).
- **O código não tem defeito.** No app, o `SessionInfoCache` manda o parse para o pool
  (`ThreadPool.UnsafeQueueUserWorkItem`); com o pool ocupado, o parse só atrasa, e o snapshot segue com a sessão
  anterior até ele chegar (`docs/01` §Desempenho). Por isso não há teste de regressão de código.
- **A correção, sem relógio** (`tests/PitWall.Connectors.IRacing.Tests/SessionInfoCacheTests.cs`, só o teste):
  - Os dois testes do parse já em andamento (`Reset_drops_the_result_of_a_parse_already_running` e
    `Change_after_reset_is_read_while_the_old_parse_is_still_running`) usam o `ParseWithInterlude`. O parse de verdade,
    ao ver o YAML do jogo antigo, roda no meio o que a thread de telemetria faz enquanto ele ainda está em andamento:
    o `Reset`, a reabertura e, no segundo, o YAML novo que chega. Tudo na mesma thread, na ordem do teste, com o
    `ManualBackground` dos outros testes. Sem `Task.Run`, sem espera, sem relógio. Uma falha dentro do intervalo fica
    guardada e é conferida depois, porque o `SessionInfoCache` trata exceção do parse como YAML inválido e a engoliria.
  - O `Background_parse_on_the_thread_pool_arrives`, que confere o padrão de verdade (o pool), passa a esperar com
    `await Task.Delay(5)` em vez de `Thread.Sleep(5)`: o teste solta a thread dele, e o parse tem onde rodar. O limite
    de 5 s ficou, só como rede de segurança.
- **Os testes ainda pegam o defeito.** Mutação 1, o `Reset` sem trocar a época (`_epoch++` comentado): falha o
  `Reset_drops_the_result_of_a_parse_already_running` (o resultado do jogo antigo entra). Mutação 2, o parse de fundo
  atendendo só um pedido: falha o `Change_after_reset_is_read_while_the_old_parse_is_still_running`. As duas foram
  desfeitas com `git checkout` e um `touch` (a data nova faz o build recompilar).
- **Os outros testes do arquivo**, revistos (na L.33 eu tinha escrito que o `SessionInfoCacheTests` "só mede ou limita
  o tempo", e estava errado para os dois acima e para o do pool):
  - os do reenvio, da troca de piloto, da troca de sessão, do Reset com o parse na fila, das três sessões e do YAML
    inválido usam o `ManualBackground` ou o parse na hora: sem thread nem relógio;
  - o da alocação do reenvio usa o `GC.GetAllocatedBytesForCurrentThread`, sem relógio;
  - o do parse recortado usa o `Stopwatch` só para escrever o tempo na saída, sem afirmar nada sobre ele.
- **Outros com espera no projeto:** os `IRacingConnectorTests` esperam (`WaitUntil`, 5 a 15 s) a thread de
  telemetria própria do conector (`new Thread`), que não depende do pool; passaram nas 40 rodadas da varredura.
- **A varredura**, depois da correção: o `test-loop.ps1 -Runs 20 -Cpus 2 -Burn 16` em todos os 8 projetos de teste,
  em Release e em Debug (320 rodadas da montagem inteira de cada projeto). **0 falhas.** Levou **1 h 47 min**:

  | Projeto | Release | Debug |
  |---|---|---|
  | Connectors.IRacing | 0 em 20 (5 min 13 s) | 0 em 20 (5 min 9 s) |
  | Core | 0 em 20 (2 min 26 s) | 0 em 20 (2 min 31 s) |
  | Licensing | 0 em 20 (2 min 11 s) | 0 em 20 (2 min 12 s) |
  | Online | 0 em 20 (2 min 32 s) | 0 em 20 (2 min 29 s) |
  | Overlays | 0 em 20 (3 min 55 s) | 0 em 20 (3 min 44 s) |
  | Recording | 0 em 20 (3 min 15 s) | 0 em 20 (3 min 20 s) |
  | Settings | 0 em 20 (6 min 58 s) | 0 em 20 (7 min 15 s) |
  | App | 0 em 20 (27 min 53 s) | 0 em 20 (25 min 40 s) |

  Nenhum outro instável apareceu. Os trabalhos de carga foram encerrados no fim de cada rodada (o `finally` do
  roteiro), e nenhum processo do PowerShell ficou para trás.
- **Um segundo instável, achado aqui e não no CI:** num `dotnet test` da solução **sem** o `--no-build`, logo depois
  de uma mudança no App, o Overlays.Tests deu 2 falhas e 448 testes em vez de 447:
  `RepositoryRulesTests.Only_the_app_knows_the_iRacing_connector(project: "PitWall.App_pmb2mcdm_wpftmp")` e
  `Project_graph_and_dotnet_versions_are_the_agreed_ones`. **Reproduzido 3 em 3** (um `touch` num `.cs` do App antes
  de cada `dotnet test`).
  - **A causa, só no teste:** o `dotnet test` da solução compila e testa os projetos em paralelo. Enquanto o WPF
    compila o XAML do App, ele cria o `PitWall.App_<sufixo>_wpftmp.csproj` ao lado do `.csproj`, fora do `obj`, e o
    `RepositoryRulesTests` o lia como um projeto a mais. O `ThirdPartyNoticesTests` varria os `.csproj` do mesmo jeito,
    sem errar a lista de pacotes (é o mesmo `.csproj`), mas podia ler um arquivo que some no meio.
  - **O CI não cai nisso:** ele compila antes e testa com o `--no-build`, sem build em paralelo. Aqui, cai quem roda o
    `dotnet test` sem o `--no-build` depois de mexer no App.
  - **A correção:** o `RepositoryRulesTests.IsBuildOutput` também trata o `*_wpftmp.csproj` como saída do build, e o
    `ThirdPartyNoticesTests` usa o mesmo filtro. A regressão: dois casos novos no
    `Build_output_is_judged_from_the_root`, o `wpftmp` (do build) e o `PitWall.App.csproj` (não). Com a regra antiga,
    o caso do `wpftmp` falha ("expected: True"); com a nova, passa. Depois, o `touch` e o `dotnet test` com build 3
    vezes: 3 verdes, com 449 no Overlays (os 447 e os 2 casos novos); e o `test-loop.ps1` do Overlays de novo, em
    Release, com `-Cpus 2 -Burn 16`: 0 falhas em 20.
- **Com isso a etapa mexe em `tests/`** (o `SessionInfoCacheTests.cs`, o `RepositoryRulesTests.cs` e o
  `ThirdPartyNoticesTests.cs`); `src/` continua sem mudança. Build com `-warnaserror` e 0 avisos em Debug e em
  Release; `dotnet test` verde nas duas, com as quatro variáveis do ambiente de teste: Core 584, Settings 324,
  Connectors.IRacing 121, Recording 11, Overlays 449, Online 117, Licensing 41, App 611 (2.258 em cada configuração);
  `dotnet format` limpo nos três arquivos tocados.

## Falta conferir (no PR)

1. ~~**Um push sem a etiqueta.**~~ Conferido no PR #57 (run 45927166151): "(só Debug)" verde, os três passos
   `skipped`, em 4 min 16 s.
2. **A etiqueta `pronto` posta:** o "(completo: Debug, Release e format)" com os três passos em `success` e o hash
   igual ao último commit. No PR #57 ele rodou o Release (run 45927655475), mas ficou vermelho pelo teste instável;
   falta o verde depois da correção.
3. **A etiqueta tirada e um push:** nenhuma execução do `unlabeled`, e o push roda o "(só Debug)", com os três
   passos `skipped`. Posta de novo, o "(completo: …)" nesse commit, com os três em `success`.
4. ~~**Outra etiqueta.**~~ Conferido no PR #57 (run 45927703881): `skipped`, sem minutos e sem cancelar a completa; o
   nome sai com o texto cru da expressão.

## Revisão 1 (26/11)

O workflow e as expressões passaram; mudaram o processo e os textos.
- **BLOQUEIA 1, a conta não fechava com o processo:** a etiqueta só no fim (a decisão 3, acima). Sai o `gh pr create
  --label pronto` do `/etapa`; o passo 8 ganha a tela e o commit dela sem a etiqueta, a etiqueta no fim, a conferência
  do check completo e a retirada antes de um commit depois dela. O mesmo em `docs/papeis.md`, `docs/10`, no template
  do PR, em `docs/decisoes.md`, no roadmap e aqui; a conta foi refeita (Tempo e minutos).
- **DEVE 1:** o aviso da pergunta do `gh run view` no `/etapa` e aqui; no `docs/10`, o `gh pr view` sozinho, com o
  hash colado nos comandos seguintes.
- **DEVE 2:** a linha de 26/11 em `docs/decisoes.md` diz que substitui em parte as de 26/11 da L.33.
- **NIT 1:** no `docs/10`, a execução com o job `skipped` e sem passos é a de outra etiqueta: usar a anterior.
- **NIT 2:** as linhas longas do `/etapa`, do `docs/papeis.md` e do `docs/10` quebradas.
- **NIT 3:** "as duas decisões" virou a linha só, com as três.

Depois: o YAML lido de novo pelo parser, e o `dotnet test` em Debug verde (os testes que leem os docs e o workflow);
`src/` e `tests/` sem mudança.

## Propostas (para o Guilherme decidir)

1. **O PR só de `docs/`** (`paths-ignore`), que a L.33 deixou como outra opção: o check não apareceria, e o `/etapa`
   precisaria dizer que o PR só de docs passa sem ele.
2. **Menos pushes no meio do PR:** cada push sem o veredito é uma execução de 8 a 10 min da cota.
3. **Tirar a segunda metade da expressão do nome** (`(não é labeled, ou é a pronto)`): o PR #57 mostrou que ela não
   faz diferença, porque o GitHub não avalia o nome de um job pulado. Fica para um próximo ajuste, para não mexer no
   workflow depois do veredito.
