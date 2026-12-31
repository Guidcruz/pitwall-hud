# PitWall HUD — contexto do projeto para o Claude Code

App desktop para Windows que mostra **overlays leves por cima de simuladores de corrida** (começando pelo iRacing). O usuário configura tudo numa janela de gerenciamento; os overlays aparecem por cima do jogo (janela sem bordas), são click-through durante a corrida e editáveis no "modo edição".

## Leia antes de qualquer tarefa
A especificação completa está em `docs/`. Comece sempre por:
1. `docs/00-visao-geral.md` — o que é o produto e os princípios
2. `docs/roadmap.md` — **em que etapa estamos** e o que fazer a seguir; as últimas notas de `docs/diario/` e as decisões em `docs/decisoes.md`
3. O documento específico da tarefa:
   - arquitetura e pastas → `docs/01-arquitetura.md`
   - cores, fontes, componentes → `docs/02-design-system.md` e `design/tokens.json`
   - telas do app (gerenciador, configurações, sobre…) → `docs/03-telas-app.md`
   - cada overlay e suas opções → `docs/04-overlays.md`
   - fórmulas (combustível, janela de pit, iRating, gaps…) → `docs/05-calculos.md`
   - variáveis do SDK do iRacing → `docs/06-dados-iracing-sdk.md`
   - textos e idiomas → `docs/09-textos-i18n.md`
   - testes e checklist de qualidade → `docs/10-testes-qualidade.md`
   - treino/quali, amarela, corrida de equipe, desconexão, DPI, riscos de desempenho → `docs/11-casos-especiais.md`

Os mockups interativos que definiram tudo estão em `design/mockups/` (veja `design/README.md`).

## Stack
- C# / .NET 10, WPF (MVVM com CommunityToolkit.Mvvm)
- Leitura do iRacing: leitor próprio da memória do SDK (IRSDKSharper não: é GPL v3) atrás de `ITelemetryConnector`; YAML com YamlDotNet
- Sem o jogo: `tools/SdkSimulator` (corrida inventada) e gravações `.pwrec` (`--replay`); painel de diagnóstico `--debug` / Ctrl+Shift+D
- Persistência: JSON em `%USERPROFILE%\Documents\PitWallHUD\`
- Idiomas: `.resx` (pt-BR, en, es), detecção automática pelo Windows
- Testes: xUnit para toda a lógica de cálculo (`PitWall.Core`)

## Regras do projeto

**As 10 regras não negociáveis** (o `revisor` e o `auditor-projeto` do orquestrador geral conferem cada uma pelo número; o que a lista não diz vem logo abaixo):
1. Toda conta fica em `PitWall.Core`, sem WPF, com teste usando os números de `docs/05` e `docs/10`.
2. Overlays só leem o `RaceSnapshot`. Nada do iRacing fora de `PitWall.Connectors.IRacing`, e "iRacing" na interface só na Ajuda e nos Créditos.
3. Internet só para atualizações. Nunca telemetria nem dados pessoais.
4. Tudo é grátis. Não há apoiador nem recurso bloqueado.
5. Texto de interface só via `.resx`, nos três idiomas.
6. Desempenho: CPU abaixo de 10 % de um núcleo e RAM abaixo de 80 MB, com 32 carros; telemetria a 60 Hz em thread própria; alocação por quadro dentro do orçamento medido em teste.
7. Só pacotes compatíveis com a GPL-3.0 (MIT, BSD, Apache-2.0, LGPL, GPL-3.0); nada GPL-2.0-only nem com licença comercial. Pacote novo entra no `Directory.Packages.props` e no `ThirdPartyNoticesTests`.
8. Quando `docs/` e o mockup divergem, vale `docs/`.
9. Segurança nos testes: nunca abrir o app na pasta de dados real, nunca falar com a produção, nada na tela com o iRacing aberto (fora a corrida de conferência), nunca pedir nem guardar a chave privada do instalador.
10. Uma etapa por branch, build e testes passando, roadmap atualizado e a nota no diário.

O que a lista não diz:
- O `RaceSnapshot` é o modelo comum: é ele que permite outros jogos no futuro (regra 2).
- Overlays: janelas WPF transparentes, `WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE` fora do modo edição.
- Desempenho (regra 6): tabelas redesenham a 5–20 Hz (configurável); o snapshot imutável é de propósito, e o teto da alocação por quadro está no `SnapshotAllocationTests` (`docs/01` §Desempenho).
- Internet (regra 3): o app só procura e baixa atualizações, nas Releases do repositório público; nada sai do PC.

## Convenções
- Namespaces `PitWall.*`; nomes de código em inglês; textos ao usuário em pt-BR/en/es.
- Um ViewModel por tela/overlay; configurações de cada overlay num record `*Settings` serializável.
- Commits pequenos.

## Quem trabalha aqui

Desde o GR-007 (decidido em 15/12/2026, aplicado em 16/12), o PitWall é trabalhado pelo
**orquestrador geral**, a sessão do Claude Code aberta em `C:\Projetos\GuiRacingApps`, junto com
os outros projetos do Guilherme. O processo
(pedidos, quadro, caminhos leve e completo, portões, agentes, modelos) está no
`C:\Projetos\GuiRacingApps\CLAUDE.md`, seção "PitWall HUD", e os agentes em
`C:\Projetos\GuiRacingApps\.claude\agents\` (`dev-pitwall`, `revisor`, `testador-regressao`,
`auditor-projeto`, `escritor`, `integrador-release`). Os agentes e os comandos que moravam aqui
(`.claude/agents/`, `.claude/skills/`) saíram; o `docs/papeis.md` ficou como história.

O que continua valendo daqui: este arquivo inteiro, menos o processo descrito nesta seção (valem
as regras do produto, os combinados de idioma, datas, decisões, perguntas e diário, a tela e o
jogo, a chave do instalador, este PC e o parágrafo das travas, abaixo). O processo (pedidos, quadro, portões,
caminhos) é o do orquestrador geral; onde os dois falarem de processo, vale o de lá.

As travas, desde o GR-007: o Claude Code não abre mais sessão neste repositório, então o
`.claude/settings.json` e o `.claude/settings.local.json` daqui deixaram de ser carregados. As
proibições e perguntas deles estão no `settings.json` do orquestrador geral, e quem chama a trava
`.git/pitwall-guard.sh` é o `guard.cjs` de lá, em todo comando que cita este repositório, como se a
sessão estivesse na `main` daqui. O `.githooks/pre-push` continua ligado; desde o GR-020 ele
libera o push no público (é o repositório do código) e passa a negar o push de tag. Por isso, cada branch
`etapa/` (caminho completo) ou `ajuste/` (leve) tem um worktree em `C:\Users\guidc\pw-wt\<slug>`,
com todo git por `git -C <wt>` e caminhos absolutos.

## Combinados com o Guilherme (antes só na memória)

**Idioma**
- Responder em português do Brasil, inclusive nas mensagens curtas entre uma ferramenta e outra.
  Conferir o idioma da resposta final antes de enviar: resumos e listas longas já escaparam para
  o inglês duas vezes. Uma mensagem curta e ambígua sobre idioma é reclamação de inglês.
- Código e identificadores em inglês; commits, docs, PRs e notas de versão em pt-BR; textos de
  interface nos três idiomas pelo `.resx`.
- Commits no estilo de sempre: pt-BR, sem prefixo, primeira linha curta, corpo com o porquê.
  Merge local: "Merge <branch>: <resumo>", com uma segunda linha
  `-m "Ok do Guilherme em <data>, nesta conversa."`. Merge do PR (no GitHub ou pelo
  `gh pr merge`): a mensagem padrão; pelo `gh pr merge`, o ok fica no comentário do PR (abaixo).

**Como o trabalho anda**
- Perguntar antes de começar cada item. Aviso no celular quando algo espera pelo Guilherme.
- **Arquivos de regra** (decisão 17 da auditoria de 27/11, revista no GR-007): este `CLAUDE.md` e
  as travas (`.claude/hooks/`, `.claude/settings*.json`, `.githooks/`) só mudam com uma frase do
  Guilherme na conversa do orquestrador geral, citada no commit. Quem aplica é o Orquestrador,
  numa branch `etapa/`, mostrando o diff antes do commit; nunca pelo caminho leve. Um subagente
  recusar uma autorização repassada é o certo.
- **Datas** (decisão 22): sempre a local do PC (`date "+%d/%m/%Y"`), nunca a de um carimbo do
  GitHub, que é UTC.
- **Decisões para o Guilherme** (decisão 22): cada uma diz se a premissa foi conferida (com
  `arquivo:linha`) ou não.
- Antes de um comando que dispara uma pergunta (o `ask` do `settings.json` do orquestrador geral
  ou o "Pode rodar?" do hook), dizer no chat qual pergunta vai aparecer e qual é a resposta
  esperada. A trava do "pode rodar" é a pergunta, e só vale se for lida: em 02/11, três foram
  aprovadas sem ler (`docs/diario/2026-11-02-travas-no-claude-code.md`).
- Toda resposta sobre o projeto termina com "📍 Versão 0.N.0 · falta para lançar: <n>" e o quadro
  do orquestrador geral, que faz o papel da antiga tabela das etapas (desde o GR-007). Todo PR
  aberto aparece no quadro com o link na própria linha, por exemplo
  `[#23](https://github.com/Guidcruz/pitwall-hud/pull/23)`, para o Guilherme chegar ao merge com
  um clique.
- **Merge do PR pela conversa** (GR-012, 16/12/2026): com o portão verde e o ok escrito do
  Guilherme na conversa do orquestrador geral, o Orquestrador roda
  `gh pr merge <n> -R Guidcruz/pitwall-hud --merge` e aparece a pergunta da trava (dizer antes,
  como as outras). A trava só pergunta nessa forma exata; qualquer outra (`--admin`, `--auto`,
  `--squash`, `--delete-branch`, outro repositório, sem número…) continua negada. O merge pelo
  GitHub continua valendo. Antes do merge, o ok fica registrado (decisão de 02/11: a conversa não
  é durável e o auditor confere o ok): um comentário no PR,
  `gh pr comment <n> -R Guidcruz/pitwall-hud --body "Ok do Guilherme em <data>, na conversa do
  orquestrador geral: \"<frase>\""`, e a mesma frase no Histórico da tarefa.
- Diário: uma nota por arquivo em `docs/diario/AAAA-MM-DD-<slug>.md`, que abre com um "Estado
  final" de até 15 linhas (decisão 22); ninguém edita a nota de
  outra branch (assim o diário não conflita). `docs/roadmap.md` e `docs/decisoes.md` continuam
  compartilhados e podem conflitar: traga a main para a branch (`git -C <wt> merge main`) e
  resolva lá, nunca na main.
- `dotnet format` confere os arquivos tocados (`--include`); o repositório ficou limpo no commit
  de espaço em branco da migração.
- Os agentes nunca apagam branch, nem local nem remota. No GitHub, a branch some sozinha no merge
  do PR (opção "Automatically delete head branches", ligada pelo Guilherme em 18/11); as cópias
  locais ficam guardadas.

**Tela, jogo e ambiente de teste**
- **O app sempre abre janela** (`--debug` abre o painel; `--replay` abre os overlays). Nada roda
  na tela sem o "pode rodar"; um teste de tela por vez (o app só abre uma cópia e a memória `-sim`
  é única).
- **O "pode rodar"** (decisões 18 e 19 de 27/11): vale para um teste. Dado antes ("quando
  terminar", "quando precisar"), vale só na mesma etapa e no mesmo roteiro, até a primeira falha ou
  o fim do dia, e nunca para a corrida de conferência. Com ele, o Orquestrador roda os roteiros de
  `tools/qa` direto (o `testador-regressao` continua com o veredito de cada commit); as fotos, o
  Orquestrador lê e diz que leu; o olho ao vivo é do Guilherme. A pergunta do hook aparece mesmo
  assim e é a trava.
- **Nunca abrir uma sessão do Claude Code no worktree `pitwall-hud-teste`**: ali não há o
  `settings.local.json` nem o hook; só o `testador-regressao` trabalha lá, por `git checkout
  --detach`.
- **Ambiente de teste, sempre, no mesmo comando**: `PITWALL_DATA_DIR` numa pasta temporária nova,
  apagada no fim (abrir o app já grava o "último uso" do perfil e o log do dia);
  `PITWALL_UPDATE_URL=http://127.0.0.1:1/releases` (ou o servidor de releases falso dos roteiros de
  atualização); `PITWALL_SDK_SUFFIX=-sim`. Sem o `PITWALL_UPDATE_URL`, o app de teste procura no
  repositório público e instalaria a versão nova por cima do app de verdade (o app também desliga a
  atualização automática fora da pasta padrão, auditoria de 23/11). O hook nega o app sem as três e
  pergunta ao Guilherme com elas.
- **Nunca com o iRacing aberto**: antes de qualquer teste na tela, conferir se o
  `iRacingSim64DX11` está rodando; se estiver, não abrir nada e perguntar (os roteiros de
  `tools/qa` abortam sozinhos). Uma exceção: a **corrida de conferência**
  (`tools/qa/race-launch.ps1`) roda com o jogo aberto e sem `-sim`, de propósito. O Guilherme
  corre; o Claude abre o script depois do "pode rodar", mede e tira prints. Montagem: build Release
  (a medição em Debug não vale; o `race-launch.ps1` usa Release por padrão), `PITWALL_MEMLOG=30`; perfil com tudo ligado, "Mostrar em" com as três sessões marcadas (Treino · Quali · Corrida) e o Radar em "Aparecer: Sempre", sons desligados;
  app com `--debug`; o `race-launch.ps1` compila antes e só liga o "Gravar" depois dos primeiros
  10 min (`-RecordAfter 600`), porque a meta da regra 6 vale sem gravação (decisão de 28/11) e
  nesses 10 min só se corre; conferir em qual monitor está o jogo; no fim, com o "pode" dele,
  copiar `recordings\` para uma subpasta `pw-corrida-AAAAMMDD-HHMM\` de
  `C:\Users\guidc\pw-gravacoes\`, com a linha no `LEIA.txt` (`docs/10` › Testes com gravações),
  antes de apagar a pasta temporária (decisão 4 de 27/11); se ele pedir para apagar a gravação,
  ela não é copiada; os prints, apagados se ele pedir. A sessão 2 (Debug, perfil de fábrica)
  segue a nota da L.1 (`docs/diario/2026-11-27-l1-conferencia.md`). O `race-launch.ps1` também usa
  pasta de dados temporária, a porta 1 nas atualizações (`PITWALL_UPDATE_URL`) e recusa a pasta de
  dados real; só o `-sim` fica de fora. O perfil "tudo ligado" sai de `perf.ps1 -Profile all`. Durante a
  corrida, o `race-shots.ps1` tira um print a cada 20 s com CPU e memória (e não para sozinho se o
  jogo fechar: pare-o no fim), e o log do app é acompanhado ao vivo. As gravações `.pwrec` dele
  são o caminho dos dados do jogo para os agentes.
- **VS Code minimizado nos testes de overlay** (combinado do Guilherme em 21/11): nos testes na
  tela com overlays e nas fotos dos roteiros, o VS Code pode ser minimizado antes de abrir o app,
  para a tela e as fotos ficarem limpas, e é restaurado no fim. Só a janela do VS Code é tocada,
  nada mais na área de trabalho. Na corrida de conferência, nada muda sem o Guilherme pedir.
- **Fotos com o layout real dele**: exigem copiar o `settings.json` e `profiles\` da pasta real
  para a pasta temporária. Pela decisão de 02/11, só o Guilherme faz essa cópia, no terminal dele;
  o Orquestrador pede e dá o comando pronto.
- **Smart App Control**: neste PC ele liga e desliga. Conferir o estado antes dos testes na tela
  (`HKLM\SYSTEM\CurrentControlSet\Control\CI\Policy`, valor `VerifiedAndReputablePolicyState`:
  0 desligado, 1 ligado, 2 avaliação);
  se o app sumir na abertura, olhar o log de eventos (".NET Runtime" e CodeIntegrity 3033/3077)
  antes de suspeitar do código. Com ele ligado, DLL recém-compilada é barrada.
- **Monitores** (conferido em 15/11 pelo `Screen.AllScreens`): três, todos a 100 %. Desde 15/11 a
  tela principal de sempre é a 2K, 2560×1440, em (0,0); embaixo dela fica o ultrawide 5120×1440 em
  (-343,1440), onde roda o jogo; à direita, um 1920×1080 em (2560,360). O Windows renumera as
  telas (em 14/11 eram `\\.\DISPLAY27` a `29`), e o app acha a tela pelo identificador estável do
  Windows, com retângulo, tamanho e nome de reserva. Dá para testar vários monitores e, pelo
  `tools/qa/set-scale.ps1`, a 1920×1080 a 125 % e a 150 %. O aviso "O Windows protegeu o
  computador" não aparece aqui.
- **Escala nos testes** (combinado do Guilherme em 27/11): o Orquestrador pode mudar a escala do
  Windows do 1920×1080 da direita para 125 % ou 150 % nos testes de escala, pelo
  `tools/qa/set-scale.ps1`, e volta a 100 % no fim; a 2K e o ultrawide não são tocados; cada
  rodada na tela continua com o seu "pode rodar".
- **Um perfil novo nasce na tela principal.** Para conferir as posições padrão numa tela, ela
  precisa virar a principal durante o teste (Configurações › Sistema › Tela › "Tornar esta a
  minha tela principal"); no fim, o Guilherme torna a 2K a principal de novo. O roteiro é o
  `tools/qa/edit-mode.ps1 -OnlyGrid`, que não mexe no mouse.
- **Roteiros**: todo roteiro novo vai para `tools/qa/` (o Windows apaga o scratchpad).
- **Dicas**: a caixa de mensagem `#32770` só fecha com `PostMessage WM_CLOSE` (o UI Automation
  não enxerga o texto nem o OK; o texto só pela foto); a bandeirada do simulador vem aos 2700 s
  (cerca de 135 s a 20×); `dotnet-trace` para o perfil de CPU
  (`%USERPROFILE%\.dotnet\tools\dotnet-trace.exe collect -p <pid> --duration 00:00:30 --format
  speedscope`; o JSON traz eventos de abrir e fechar por função: somar as durações de cada
  `frame` do speedscope, que é a função, dá o tempo de cada uma).

**Chave do instalador**
- Desde o GR-020 não há licença. A única chave é a privada do instalador, em
  `%LOCALAPPDATA%\PitWallHUD-release` (`docs/01` › Distribuição e atualização): o `build/publish.ps1` e o
  `InstallerTool` recebem só o caminho dela; ler, imprimir ou copiar a chave, nunca.

**Este PC**
- O repositório mora em `C:\Projetos\GuiRacingApps\repos\pitwall-hud`, com o worktree de teste em
  `C:\Projetos\GuiRacingApps\repos\pitwall-hud-teste` (desde 15/12; antes ficava em
  `OneDrive\Projetos Tech`). A pasta de dados real não mudou. O orquestrador geral é o
  `C:\Projetos\GuiRacingApps\CLAUDE.md`; o `FABLE_DISPONIVEL` fica no topo dele.
- OneDrive com sincronização desligada; Documentos redirecionado para `OneDrive\Documentos`. A
  pasta de dados real (`OneDrive\Documentos\PitWallHUD`) é proibida, fora a leitura de `logs\`.
- `dotnet` no PATH do Git Bash; SDKs 10.0.401 e 8.0.425, sem `global.json`.
- O `bash` do PATH do Windows é o do WSL; o hook chama o do Git pelo caminho completo.
- PowerShell 5.1: `-Encoding UTF8` grava com BOM; `utf8BOM` só existe no 7. Todo `.ps1` com
  acento em UTF-8 com BOM (`tools/qa/ensure-bom.ps1`; o teste `PowerShellEncodingTests` cobra).
  A ferramenta Write grava sem BOM: depois de criar um `.ps1` com ela, rodar o `ensure-bom.ps1`.
- Pela ferramenta Bash, a política de execução do PowerShell é `Restricted`: todo `.ps1` roda com
  `powershell -NoProfile -ExecutionPolicy Bypass -File ...`.
- As travas (`.git/pitwall-guard.sh`, `core.hooksPath`) são instaladas pelo Guilherme. Mudou
  `.claude/hooks/guard.sh` num merge, ele reinstala: `cp .claude/hooks/guard.sh
  .git/pitwall-guard.sh`. Quem chama a cópia instalada é o orquestrador geral
  (`C:\Projetos\GuiRacingApps\.claude\hooks\guard.cjs`); sem ela, os comandos do PitWall ficam
  bloqueados. O `.claude/settings*.json` daqui só valeria numa sessão aberta neste repositório,
  o que não se faz mais.

## Planejamento (depois da divisão do docs/08)

- `docs/roadmap.md`: as etapas com caixas, por versão.
- `docs/diario/`: as notas "_Andamento (data)_" (as antigas, migradas, e uma nova por arquivo),
  as medições de desempenho e a lista do que falta conferir no jogo.
- `docs/decisoes.md`: a tabela das decisões (data, uma linha, porquê, onde se reflete).
- `docs/08-roadmap-etapas.md`: fica, curto, apontando para os três (o código cita esse caminho).
- Mockup: o artifact "PitWall HUD – Conceito"; as fontes `.dc.html` em `design/mockups/`.

## Repositórios

- Desde o GR-020, um só: o público `Guidcruz/pitwall-hud`, com o código (GPL-3.0-or-later) e as
  Releases, de onde o app se atualiza. Branches, PRs e merges acontecem lá. A release (tag,
  instalador, notas) só o Guilherme publica; as travas negam o push de tag e toda escrita nele pela
  API (Releases, conteúdo, proteção da `main`, chaves, colaboradores, webhooks, Actions): PR,
  comentário, etiqueta e merge vão pelo `gh pr`. As travas locais continuam (hook e `.githooks/pre-push`, ligado pelo
  `core.hooksPath` com o caminho absoluto `...\pitwall-hud\.githooks` da pasta principal: todo
  push, de qualquer worktree, roda a cópia da `main`; as camadas estão em "Quem trabalha aqui").
  Os commits saem com o e-mail privado do GitHub (`78066408+Guidcruz@users.noreply.github.com`,
  no `git config` deste repositório): a conta recusa o push quando o último commit traz o e-mail
  pessoal.
- O privado antigo, onde o código morou até o GR-020, fica arquivado (só leitura), com a história.
- `simracing-tools-web`: o site guiracing.app, estático, sem servidor. Trabalhado pelo mesmo
  orquestrador geral.
