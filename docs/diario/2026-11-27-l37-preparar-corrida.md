# L.37 Preparar a corrida de conferência e a medição de desempenho (2026-11-27)

## Estado final
- **Pronta** (28/11): o teste na tela do `record-after.ps1` passou 8 de 8 no `2113f15`.
- O `perf.ps1` e o `race-launch.ps1` compilam antes de abrir e dizem o commit e a data do `PitWallHUD.dll`; um `.bad`
  reprova os dois; o `perf.ps1` conta os overlays visíveis e dá PASSOU/FALHOU pelas médias (decisões 1 e 25).
- O app escreve um `[WRN]` quando o `JsonStore` grava um `.bad`. Mais sete roteiros compilam antes; quatro ainda só
  conferem o `.exe`. O `set-scale.ps1` confere o PerMonitorV2 e recusa com o app aberto (decisão 14).
- Comando fixo da L.35 no `tools/qa/README.md` e no `docs/10` (decisão 26); a meta de RAM é a média (`docs/01`).
- Medição da L.35 no simulador (28/11, `75a6676`): 32 carros 7,96 % e 72 MB, PASSOU; 60 carros 8,47 % e 93 MB, sem
  meta; com gravação 8,43 % e 84 MB.
- Decisão do Guilherme de 28/11: a meta vale sem gravação. O `race-launch.ps1` liga a gravação depois de
  `-RecordAfter` (600 s), o `race-shots.ps1 -Data` separa o trecho sem gravação e o `perf.ps1 -Record` sai sem meta.
- Testes: `QaScriptsTests` (novo, 6), `JsonStoreTests` (+3), `JsonStoreLogTests` (novo, 1); build e testes verdes em
  Debug e Release.
- Fica para a L.1: a medição no jogo nos primeiros 10 min da S1, sem gravar. Sem decisão: o build nos quatro roteiros
  que só conferem o `.exe`.

_Andamento (2026-11-27)_

Item L.37, aprovado pelo Guilherme em 27/11 ("pode começar"; decisões 1, 14, 25 e 26 da auditoria de 27/11,
"Recomendados"). Branch `etapa/l37-preparar-corrida`, criada da `main` em `68ca1e7`, no worktree
`C:\Users\guidc\pw-wt\l37-preparar-corrida`. Não houve "pode rodar": o app não abriu, nenhum roteiro que abre o app
rodou. Rodaram só o `dry-check.ps1` e o `ensure-bom.ps1` (não abrem nada), o `set-scale.ps1 -SelfTest` (telas e
processos inventados) e o `set-scale.ps1 -WhatIf` (leu as telas: as três a 100 %, a 1920×1080 em `\\.\DISPLAY2`, e o
PerMonitorV2 ficou certo; nada gravado). A escala não mudou.

## Por quê

Na medição prévia de 27/11 o `perf.ps1` rodou o Release de 15/11, que estava em `bin` e não foi compilado de novo. Esse
binário não entendia o "Mostrar em" da versão 5 do perfil: o `JsonStore` guardou o `Padrão.json.bad`, o app abriu o
perfil padrão (só o Standings) e mediu outra coisa (1,81 % de um núcleo e 44 MB, descartado). Nada no log dizia isso, e
o roteiro apagou a pasta no fim. O `race-launch.ps1` da corrida de conferência tinha o mesmo risco.

## O que mudou

**`perf.ps1`.** Antes de abrir: recusa com o `SdkSimulator` aberto; compila o app e o simulador no `-Config` (Release
por padrão), como o `game-screen.ps1`; se falhar, "RESULTADO: FALHOU (build)". A primeira linha é
`binário: commit <hash>[ (com mudanças não commitadas)] · PitWallHUD.dll de <data> · <Config>`. Em cada amostra, a
coluna `overlays` ("visíveis/esperadas"): as janelas de primeiro nível do processo, visíveis e com os quatro estilos
dos overlays fora do modo edição (`WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE`, como o
`OverlayWindow`), por `EnumWindows`, `GetWindowThreadProcessId`, `IsWindowVisible` e `GetWindowLongW`. A esperada é 9,
11 com o `-InputsSplit` (o Inputs vira 3 partes), o tamanho do `-Overlays` (mais 2 com o Inputs separado) ou 1 no
`-Profile default`. A amostra com menos fica marcada com `<<` e reprova. O Inputs e o Radar só aparecem com o jogador
ao volante, e o simulador nunca o tira da pista (`IsOnTrack` 1 e `IsInGarage` 0 o tempo todo): não há falso alarme
esperado. No resumo, a linha "regra 6": CPU média de um núcleo abaixo de 10 % e memória privada (conjunto de trabalho
privado, a métrica do `docs/01`) média abaixo de 80 MB, cada uma com PASSOU ou FALHOU, as máximas junto, só como
informação. Com mais de 32 carros, "SEM META" (não conta no resultado); numa configuração mais leve que a da regra
(menos carros, menos overlays, o padrão), o veredito vem com o aviso de que não prova a meta. Antes de apagar a pasta:
um `.bad` em `profiles\` dá "perfil recusado: o app abriu o padrão"; outro `.bad`, o nome dele. Com `-Record`, o tamanho
do `.pwrec` (sem ele, ou sem o botão Gravar, reprova). A última linha é "RESULTADO: PASSOU" ou "RESULTADO: FALHOU
(<motivos>)".

**`race-launch.ps1`.** Compila o app no `-Config` antes de abrir ("RESULTADO: FALHOU (build)" sem abrir nada) e diz a
mesma linha do binário. Como a pasta é guardada, faz sentido a procura do `.bad` nos dois momentos: antes de abrir, um
`.bad` que já esteja na pasta quer dizer que uma abertura anterior recusou um arquivo e pode ter gravado o padrão no
lugar (o `robustness.ps1` mostra que o perfil é regravado), e o roteiro recusa e pede uma pasta nova; depois de a
janela principal aparecer (as configurações já foram lidas), um `.bad` novo fecha o app de teste e dá "perfil recusado:
o app abriu o padrão" e "RESULTADO: FALHOU (perfil recusado)". Com o jogo aberto, o build leva uns segundos de CPU:
rodar antes de entrar no carro (no README).

**No app.** O `JsonStore.BadCopySaved` (caminho, motivo) avisa depois de gravar o `.bad`; o motivo é a mensagem do
leitor de JSON e, se ela não traz, o campo (`ex.Path`). O `JsonStoreLog.WarnTo` (novo, `src/PitWall.App/Logging`)
escreve `"{File} não abriu ({Reason}): a cópia ficou em {Copy}, e o app seguiu com o padrão no lugar dele"`, só com o
nome dos arquivos, como os outros avisos do store; o app assina logo depois do `AppLog.Initialize`, antes de ler
qualquer arquivo. O arquivo de versão mais nova (sem `.bad`) não avisa por aqui: ele já tem o aviso dele.

**Os outros roteiros.** `exit-test.ps1` (só o simulador: o app é do `race-launch.ps1`), `inputs-split.ps1`,
`map-shot.ps1` (o simulador só sem `-Replay`), `overlay-shot.ps1`, `robustness.ps1`, `startup-failure.ps1` e
`storage-notices.ps1` ganharam o mesmo bloco de build, depois das travas. Ficaram de fora, porque não é a mesma linha
(eles conferem que o `.exe` existe e param com "rode dotnet build", dentro de travas próprias do ambiente, e o build
entra junto com elas): `activation.ps1`, `app-screens.ps1`, `backup-profiles-updates.ps1` e `special-cases.ps1`. O
`smoke-publish.ps1` abre o app publicado (`artifacts\publish`), de propósito.

**`set-scale.ps1`.** O `SetProcessDpiAwarenessContext` agora tem o retorno e o erro conferidos, junto com o contexto da
thread (`AreDpiAwarenessContextsEqual`): se o processo já estava em PerMonitorV2, a chamada falha com acesso negado e
isso vale. Sem PerMonitorV2, para antes de ler as telas (código 7). Recusa com o PitWall HUD, o `SdkSimulator` ou o
`FakeSupportServer` abertos (6), como o `dpi-scale.ps1`. O `-SelfTest` que falha sai com 8, e não mais com o 1 do
iRacing; ele confere também as recusas por processo, com listas inventadas (18 casos, todos passaram).

## Testes
- `QaScriptsTests` (novo, `PitWall.Overlays.Tests`, ao lado do `PowerShellEncodingTests`), lendo os `.ps1` como texto:
  o `perf.ps1` e o `race-launch.ps1` têm um `& dotnet build ... -c $Config` do app (e, no `perf.ps1`, do simulador),
  o `rev-parse --short HEAD`, o `PitWallHUD.dll`, o `*.bad` e o "perfil recusado" antes do primeiro `Start-Process`; o
  `perf.ps1` tem as médias contra 10 e 80, o `RESULTADO: PASSOU` e a contagem por `EnumWindows`; todo roteiro que abre o
  app ou o simulador compila antes (fora os quatro listados e o `smoke-publish.ps1`); e todo roteiro que abre o app
  define as quatro variáveis (o achado Q8), com o `race-launch.ps1` definindo três e nunca o `PITWALL_SDK_SUFFIX`.
- `JsonStoreTests`: o `.bad` avisa com o arquivo e o motivo; um valor que esta versão não converte avisa com o campo;
  arquivo bom, que não existe ou de versão mais nova não avisam.
- `JsonStoreLogTests` (novo, `PitWall.App.Tests`): um perfil recusado pelo `SettingsStore` deixa um `[WRN]` com o nome
  do arquivo, o da cópia, o campo e "seguiu com o padrão", sem o caminho da pasta.
- `dotnet build -warnaserror` em Debug e em Release: 0 avisos. `dotnet test` nas duas, com as quatro variáveis e uma
  pasta temporária: Core 598, Online 117, Licensing 41, Overlays 470, Recording 11, Settings 352, IRacing 121, App 645.
- `dry-check.ps1` nos dez roteiros tocados: OK (o C# do `perf.ps1` e do `set-scale.ps1` compila no PowerShell 5.1).
  `ensure-bom.ps1`: nada a corrigir. `dotnet format --verify-no-changes --include` nos seis `.cs`: sem mudanças.

## A medição da L.35 (com o "pode rodar")
Na pasta principal depois do merge, ou no worktree antes, sem o jogo, um de cada vez:
```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\perf.ps1 -Profile all -InputsSplit -Drivers 32 -Seconds 600 -YamlEvery 5
powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\perf.ps1 -Profile all -InputsSplit -Drivers 60 -Seconds 600 -YamlEvery 5
powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\perf.ps1 -Profile all -InputsSplit -Drivers 32 -Seconds 600 -YamlEvery 5 -Record
```
Cada uma leva uns 12 min. O que olhar: a primeira linha (o commit tem de ser o da main de hoje, sem "mudanças não
commitadas"), a coluna `overlays` em 11/11 em todas as amostras, nenhum "perfil recusado", a linha "regra 6" e o
`RESULTADO`. A de 60 carros sai com "SEM META". Com o `-Record`, a janela principal abre e é minimizada pelo roteiro.

## No roadmap
A caixa L.37 (que veio da main com o registro da auditoria, `eae9c6b`) diz o que foi feito, com o link desta nota, e
fica `[ ]` até o portão da rodada 3 (a medição no simulador já rodou: abaixo). O comando da L.35 já estava na caixa dela. Ficou anotado na L.37,
pendente e sem decisão, o build nos quatro roteiros que só conferem o `.exe` (`activation`, `app-screens`,
`backup-profiles-updates`, `special-cases`).

## Rodada 2 (revisão do `ac9181e`)
- A main entrou na branch (`git merge main`, sem conflito), e a caixa da L.37 foi atualizada aqui (o BLOQUEIA da regra
  10, que vinha de eu não poder mexer no roadmap na rodada 1).
- `perf.ps1`: o aviso de "não prova a meta" contava as janelas esperadas e não os overlays ligados (com `-InputsSplit`
  e um overlay a menos, a esperada dava 10 e o aviso sumia); agora conta os overlays e também vale para `-Config` que
  não é Release, `-DefaultColumns`, um `-ClassTop` menor que o padrão e `-TableHz` abaixo de 10, dizendo qual.
- `race-launch.ps1`: o `.bad` antigo é procurado antes do build (uma pasta reaproveitada é recusada sem gastar CPU com
  o jogo aberto), e o `.bad` de perfil ("perfil recusado: o app abriu o padrão") sai separado do de outro arquivo
  ("arquivo recusado", como o `settings.json.bad`), como no `perf.ps1`; os dois reprovam.
- `JsonStoreTests.Bad_copy_is_reported_with_the_file_and_the_reason` não depende mais do texto "LineNumber" do
  System.Text.Json: confere o arquivo, a cópia (igual ao original) e o campo `$.userName`.

## Medição da L.35 (simulador)

_Andamento (2026-11-28)_

O Orquestrador rodou os três comandos acima no `75a6676`, com o "pode rodar" do Guilherme e o VS Code minimizado, sem o
jogo. Em todas: o binário `75a6676` em Release, de 28/11 08:52, 16 núcleos lógicos, 11/11 overlays visíveis em todas
as amostras e nenhum perfil recusado. Os logs ficaram no scratchpad da sessão (`perf-l35-32.log`, `perf-l35-60.log` e
`perf-l35-32-record.log`); conferi os números neles.

| Rodada | CPU média de um núcleo (máx) | Memória privada mín / média / máx | Veredito |
| --- | --- | --- | --- |
| 32 carros, `-InputsSplit -Seconds 600 -YamlEvery 5` | 7,96 % (12,36 %) | 67 / 72 / 79 MB | PASSOU |
| 60 carros | 8,47 % (11,64 %) | 88 / 93 / 95 MB | SEM META |
| 32 carros com `-Record` (`.pwrec` de 21,9 MB) | 8,43 % (10,93 %) | 79 / 84 / 91 MB | FALHOU (memória), no roteiro de então |

Contra 14/11 (a L.8 e a L.9, 7,8 % e 69 MB): subiu um pouco e continua dentro da meta sem gravação. A gravação soma
uns 12 MB de memória e pouco de CPU.

**Decisão do Guilherme** (28/11, "recomendado", nesta conversa): a meta da regra 6 vale para o app como o usuário o
usa, **sem gravação**, porque a gravação é ferramenta de diagnóstico e fica desligada para o usuário. Na corrida de
conferência, os primeiros 10 min da S1 ficam sem "Gravar", para a medição, e depois a gravação é ligada. O custo da
gravação fica registrado à parte; reduzi-lo é item para depois da 0.1.0.

## Rodada 3 (a medição sem gravação)

_Andamento (2026-11-28)_

- **O `race-launch.ps1` ligava a gravação sozinho** (apertava "Gravar" pelo UI Automation logo ao abrir). Ganhou o
  `-RecordAfter <segundos>`, com padrão 600. Com ele, o roteiro minimiza o painel de diagnóstico e a janela principal,
  espera, e só então aperta "Gravar" e fecha o painel. O painel não pode fechar antes: o único caminho para abri-lo de
  novo é o Ctrl+Shift+D, que é atalho da janela principal (`MainWindow.xaml`) e precisaria de teclado com a janela do
  app em foco, tirando o foco do jogo no meio da corrida. Minimizado, ele não atualiza a tabela nem nada pesado
  (`TelemetryDebugViewModel.Paused`; só o texto de estado, a 5 Hz). Nada de mouse nem de teclado, e o foco fica com o
  jogo. Se o app fechar antes, o roteiro diz e para. O roteiro fica rodando durante a espera: o Orquestrador o abre em
  segundo plano e o `race-shots.ps1` junto. `-RecordAfter 0` liga na hora, como antes; o `exit-test.ps1` passa
  `-RecordAfter 0`.
- **Precisa da tela, na S1:** que o "Gravar" pega pelo UI Automation com o painel minimizado. O WPF não confere a
  visibilidade no Invoke de um botão, mas eu não rodei. Se não pegar, o roteiro diz "não deu para apertar Gravar" e a
  gravação é ligada à mão (Ctrl+Shift+D › Gravar), já fora dos 10 min.
- **O `race-shots.ps1 -Data <pasta>`** (a mesma do `race-launch.ps1`) ganhou a coluna `gravando` no `uso.csv` (1 com um
  `.pwrec` em `recordings\`). O status traz a média do trecho sem gravação, e o fim traz as médias dos dois trechos: o
  sem gravação com PASSOU/FALHOU contra a regra 6 (CPU média < 10 % de um núcleo, memória privada média < 80 MB) e o
  com gravação à parte, sem meta. Ele só lista a pasta e recusa a pasta de dados real. Rodei a seco, com
  `-MaxMinutes 0` e uma pasta vazia: o cabeçalho novo e as duas linhas "nenhuma amostra".
- **O `perf.ps1 -Record`** sai "SEM META com a gravação" e não conta no resultado, como os 60 carros.
- **`QaScriptsTests`:** o teste novo `Conference_race_measures_the_first_minutes_without_recording` confere:
  - o `-RecordAfter 600`;
  - a espera antes do Invoke, com o painel minimizado;
  - nenhum `SendKeys` nem `keybd_event` no roteiro;
  - o `-RecordAfter 0` no `exit-test.ps1`;
  - a coluna `gravando` e o veredito do trecho sem gravação no `race-shots.ps1`;
  - o "SEM META" do `-Record` no `perf.ps1`, antes de as metas entrarem no resultado.
- **Docs:**
  - `docs/01` §Desempenho: a meta vale sem gravação, e a medição de 28/11;
  - `docs/10` (regra 6): o mesmo, com os números;
  - `docs/roadmap.md`:
    - a L.35 com a parte do simulador feita e o jogo aberto;
    - a L.37 com a rodada 3;
    - em "Depois da 0.1.0", reduzir a memória da gravação;
  - `docs/decisoes.md`: a linha de 28/11;
  - `tools/qa/README.md`: os passos 3 e 4 da corrida e a seção da medição.
- **O `CLAUDE.md` ficou como estava.** A montagem da corrida que diz "Gravar ligado" é do Orquestrador, na L.38.

## Rodada 4 (revisão do `b1506e1`)

_Andamento (2026-11-28)_

A revisão aprovou o `b1506e1`, e o testador passou. Ficaram 1 DEVE e 4 NITs; o Guilherme autorizou a 4ª rodada
("recomendado", 28/11), pela decisão 21.
- **DEVE:** no trecho sem gravação, o painel de diagnóstico fica aberto e minimizado, e o app pesa um pouco mais que o do
  usuário; a folga na memória era de 8 MB. O passo 3 da corrida no `tools/qa/README.md` e a linha do veredito do
  `race-shots.ps1` agora dizem: "o trecho sem gravação tem o painel de diagnóstico aberto e minimizado: um pouco mais
  pesado que o app do usuário; um FALHOU por pouco na memória se compara com o perf.ps1 sem -Record antes de concluir".
- **`race-shots.ps1`:**
  - só conta como gravando um `.pwrec` com `CreationTime` a partir do começo do roteiro (`$start`);
  - a lista da pasta real ganhou as duas do `%OneDrive%`, como no `race-launch.ps1`;
  - as médias dos trechos deixam de fora os primeiros 20 s do app (`$app.StartTime`, como o aquecimento do `perf.ps1`),
    e a linha diz "sem os primeiros 20 s do app". Antes não deixava: só a CPU da primeira amostra ficava vazia. As
    linhas do `uso.csv` continuam todas;
  - ganhou o `-GameProcess` (padrão o iRacing), para o teste sem o jogo.
- **`race-launch.ps1`:** o `Close()` do painel fica num `try` e vira aviso, sem erro vermelho. O roteiro também anota a
  janela da frente (`GetForegroundWindow`) antes de apertar "Gravar" e depois de fechar o painel: "foco: o mesmo…", ou
  um aviso.
- **O teste de 30 s na tela, `tools/qa/record-after.ps1` (novo):**
  - prepara uma pasta nova em `%TEMP%` com o `perf.ps1 -PrepareOnly -InputsSplit`;
  - compila o simulador e o abre com `PITWALL_SDK_SUFFIX=-sim`;
  - abre o `race-shots.ps1 -Data <pasta> -GameProcess SdkSimulator -Interval 5` em segundo plano;
  - roda o `race-launch.ps1 -RecordAfter 30 -Config Debug -Data <pasta>` com o `-sim` no ambiente, como o
    `exit-test.ps1`. O `race-launch.ps1` define a pasta, a API e as atualizações na porta 1 e compila o app;
  - confere que o "Gravar" pegou, que o `.pwrec` foi criado pelo menos 30 s depois de o app abrir, que o painel fechou
    sem aviso e que o foco foi o mesmo;
  - espera 15 s com a gravação ligada e fecha o app; aí o `race-shots.ps1` termina sozinho com as duas médias, e o
    roteiro confere o `uso.csv` com linhas sem e com gravação;
  - fecha o simulador e o `race-shots.ps1` e apaga as duas pastas;
  - travas: o iRacing, o app, o simulador e o servidor falso abertos abortam;
  - não usa mouse nem teclado.

  Não rodei: abre janela. Conferi a seco com o `dry-check.ps1`, e o `race-shots.ps1` rodou com `-MaxMinutes 0`.
- **Revisão do `e18a39f`:**
  - o `record-after.ps1` pegava o primeiro processo `PitWallHUD` e podia ler ou fechar o app de verdade aberto no meio do
    teste. Agora o app de teste é só o do pid que o `race-launch.ps1` imprime, com o executável da build desta pasta,
    tanto no `StartTime` quanto no `Kill()` e no `finally`. Sem ele, o passo reprova e nada é fechado. O
    `QaScriptsTests` cobra que só o `$testApp`, o `$sim` e o `$shots` são fechados;
  - o simulador passou de 180 para 300 s, porque o build Debug do `race-launch.ps1` pode atrasar.
- **Teste na tela de 28/11, 10:27, no `8b116d8`** (com o "pode rodar" do Guilherme), 6 de 8 passos passaram: o app foi
  achado pelo pid 17116; o "Gravar" pegou com o painel minimizado, aos 33 s; o `.pwrec` foi criado; o painel fechou sem
  aviso; o foco ficou o mesmo, na janela 65822. Os 2 que falharam vieram de um defeito real do `race-shots.ps1`: ele
  começou às 10:27:50, viu o simulador e às 10:27:55 escreveu "o PitWall HUD fechou: fim", com 0 amostras, porque o app
  só abriu depois, quando o `race-launch.ps1` terminou de compilar (uns 70 s). Na corrida, os dois também são abertos
  juntos, e a medição da S1 se perderia. A correção: o `race-shots.ps1` espera o app aparecer, dizendo "aguardando o
  PitWall HUD", com o prazo `-AppWaitMin` (padrão 5 min, que dá para o build e para o jogo carregar). O "fechou" só vale
  depois de o app ter sido visto aberto; passado o prazo, sai com aviso e "sem veredito". O `record-after.ps1` não
  precisou de ajuste (o `-MaxMinutes 6` dele cobre a espera), e o `QaScriptsTests` cobra a espera antes do "fechou".
- **Teste na tela de 28/11, 10:32, no `2113f15`** (o "recomendado, pode rodar" do Guilherme): **passou 8 de 8**. O app
  foi achado pelo pid 11892; o "Gravar" pegou com o painel minimizado, aos 33 s; o painel fechou sem aviso; o foco
  ficou o mesmo, na janela 65822; o `race-shots.ps1` esperou o app (aguardando às 10:32:51, aberto às 10:33:01) e deu
  as médias: sem gravação 7,90 % de um núcleo e 65 MB, PASSOU, 3 amostras; com gravação 13,84 % e 70 MB, sem meta.
- **`QaScriptsTests`:** o teste da medição sem gravação ganhou:
  - o filtro por `CreationTime`;
  - o aquecimento e a frase na saída;
  - a pasta do `%OneDrive%`;
  - o aviso do painel;
  - o `try` antes do `Close()`;
  - as duas leituras da janela da frente;
  - no `record-after.ps1`: o `-sim`, o `-RecordAfter`, o `race-shots.ps1 -Data -GameProcess SdkSimulator` e a pasta
    apagada no fim.

## Fora do escopo
- O resto do achado 3 do eixo código da auditoria (o `set-scale.ps1` supor a volta a 100 % e a pergunta genérica do
  hook) não estava nos critérios.
- Em cada commit, o Git avisou "failed to delete .git/worktrees/registro-auditoria-27-11: Permission denied" (a limpeza
  automática de worktrees); os commits saíram. Não mexi em `.git`.
