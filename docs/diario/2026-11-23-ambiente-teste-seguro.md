# Ambiente de teste seguro: a quarta variável e a atualização automática (2026-11-23)

Item 2 da auditoria geral de 23/11 (decisões 4 e 14; achados C4, Q6, Q13 e Q14), aprovado pelo Guilherme ("pode
começar o 2"). Branch `etapa/ambiente-teste-seguro`, criada da `main` em `1b20652`, no worktree
`C:\Users\guidc\pw-wt\etapa-ambiente-teste`. Nada foi aberto na tela: nem o app, nem os roteiros de `tools/qa`.

## O problema
O app de teste consultava o repositório público de atualizações: o `AppLinks.Updates` cai no GitHub sem o
`PITWALL_UPDATE_URL`, o "Atualizar automaticamente" nasce ligado e o `UpdateService` procura um minuto depois de abrir,
fora do jogo. Com uma versão pública maior, ele baixaria o instalador e o abriria em silêncio numa saída normal, por
cima do app de verdade do PC. Hoje é latente (não há versão publicada); passaria a valer com a 0.1.0. O hook só
cobrava três variáveis, e 11 roteiros abriam o app sem a quarta. O `run-all.ps1` matava qualquer `PitWallHUD` pelo
nome, inclusive o app de verdade.

## O que mudou
- **App, defesa em profundidade.** `AutoUpdatePolicy` (em `PitWall.Settings`, sem WPF): a atualização automática só
  age na pasta de dados padrão (`AppPaths.IsDefault`). Com `PITWALL_DATA_DIR` apontando para outra pasta, ela fica
  desligada seja qual for a opção do Sobre: o `UpdateService` não procura pelo relógio, não baixa sozinho, e o app
  não instala ao fechar nem ao abrir com o Windows (`UpdateService.AutoOn`, usado no `App.xaml.cs` e no Sobre). O log
  diz, ao abrir: "Atualização automática desligada: a pasta de dados não é a padrão (PITWALL_DATA_DIR, ambiente de
  teste): o app não procura, não baixa nem instala sozinho; só pelo botão do Sobre". A opção salva no `settings.json`
  não muda.
  - Com o `PITWALL_UPDATE_URL` definido, vale a URL dada, como antes: o `backup-profiles-updates.ps1` só usa o
    "Verificar atualizações" (com `"auto": false`) contra o servidor de releases dele, e continua igual.
  - No Sobre, o "Baixar e instalar" e o detalhe "instala ao fechar" seguem o automático de fato (`AutoOn`), e não a
    opção crua: sem isso, numa pasta de teste com a opção ligada, a versão encontrada ficaria sem botão para baixar.
  - Nenhum texto de interface novo.
- **Hook.** `PITWALL_UPDATE_URL` é a quarta variável exigida para abrir o app (`app_env_view`, nas duas visões, a de
  sempre e a do bash): faltando ou vazia, nega com as outras que faltam ("PITWALL_UPDATE_URL(http://127.0.0.1:1/releases)");
  fora do PC, nega ("seriam as atualizações públicas"). Aceita o que o `PITWALL_API_URL` aceita: `http(s)://127.0.0.1`
  ou `localhost`, com qualquer porta (a 1 dos roteiros e a porta livre do servidor de releases falso). O
  `.git/pitwall-guard.sh` não foi tocado: o Guilherme reinstala depois do merge
  (`cp .claude/hooks/guard.sh .git/pitwall-guard.sh`).
  - A corrida de conferência: o hook só vê `race-launch.ps1` e continua perguntando; quem define a quarta variável é
    o roteiro.
- **Roteiros (`tools/qa`).** Todo roteiro que abre o app define o `PITWALL_UPDATE_URL=http://127.0.0.1:1/releases` no
  mesmo bloco das outras e a tira no mesmo `Remove-Item`: `edit-mode`, `game-screen`, `inputs-split`, `map-shot`,
  `overlay-shot`, `perf`, `race-launch`, `robustness`, `smoke-publish` e `startup-failure`. O `exit-test.ps1` abre o
  app pelo `race-launch.ps1` (ganhou só um comentário). `activation`, `app-screens`, `special-cases` e
  `backup-profiles-updates` já definiam.
  - **`race-launch.ps1`** recusa a pasta de dados real e o que estiver dentro dela, com a guarda do
    `perf.ps1 -PrepareOnly` (as quatro escritas e as duas do `%OneDrive%`), pelo caminho como o PowerShell o entende,
    e diz por quê. Recusa também um `-Data` que o PowerShell não resolve: sem isso, o `$env:PITWALL_DATA_DIR` ficaria
    vazio e o app abriria na pasta real. Abre o app com o caminho já resolvido, o mesmo conferido.
  - **Proposta do roadmap (`IsRealData`):** o `app-screens.ps1` e o `activation.ps1` ganharam o `FullPath` e o
    `IsRealData` do `map-shot.ps1` (o caminho resolvido pelo PowerShell; o que não dá para resolver é recusado). O
    `activation.ps1` também ganhou a escrita `OneDrive\Documents`, que faltava.
  - **`run-all.ps1`:** aborta no começo se houver um `PitWallHUD` aberto, com o pid e o caminho. Entre um roteiro e
    outro, fecha só o processo (`PitWallHUD`, `SdkSimulator`, `FakeSupportServer`) que não estava aberto no começo e
    cujo executável fica dentro de `-Root`; o resto fica aberto e aparece na saída.
  - Os passos "Enviar", "Ativar", "Perdeu" e "claim" foram procurados antes e não mudaram (só existem no
    `activation.ps1` e no `app-screens.ps1`, fora dos trechos tocados).
- **Docs:** `CLAUDE.md` (Ambiente de teste e a corrida de conferência), `tools/qa/README.md` (as quatro variáveis, a
  corrida, o `run-all.ps1`), `docs/01` (Distribuição), `docs/10` (regra 9), uma linha em `docs/decisoes.md` e a
  proposta do `IsRealData` marcada no roadmap.

## Conferido
- `dotnet build PitWallHUD.sln`: 0 avisos.
- `dotnet test PitWallHUD.sln` verde: Core 557, Settings 292, Overlays 425, Connectors.IRacing 118, Online 82,
  Licensing 38, App 326, Recording 11.
  - Novos: `AutoUpdatePolicyTests` (Settings, 5 casos: na pasta padrão a opção decide; numa pasta de teste fica
    desligada com a opção ligada e o motivo cita o `PITWALL_DATA_DIR`; a variável apontando para a pasta padrão é a
    pasta padrão; ligada no padrão) e `UpdateServiceAutoTests` (App, 2 casos, com um servidor de mentira: na pasta de
    teste acha a versão 9.0.0, fica em "disponível", só pede a lista e o log diz por quê; na pasta padrão o download
    começa sozinho). Com o `AutoOn` lendo só a opção, como antes, o primeiro falha ("Expected service.AutoOn to be
    False, but found True").
- `dotnet format --verify-no-changes --include` nos `.cs` tocados: sem mudanças.
- **Bateria do hook** (`.claude/hooks/test-guard.sh`): 31 sondas da `main` ganharam a quarta variável (as 14 que
  esperavam "pergunta" com três e 17 que negam por um motivo só, para continuarem isolando aquele motivo), e a seção
  v18 tem 25 novas (17 negam: só as três, vazia, o GitHub, outro host, sem esquema, `X=v;` sem export, `env -u`; 7
  perguntam: a porta 1, `localhost`, a porta do servidor falso, esquema em maiúsculas, `export`, `Start-Process` no
  PowerShell, o `race-launch.ps1`; 1 libera: o simulador só com o `-sim`).
  - bateria nova no hook novo: 1426 passaram, 0 falharam;
  - bateria nova no hook da `main`: 1409 passaram, 17 falharam (as 17 negações novas, que a `main` pergunta);
  - bateria da `main` no hook da `main` (antes de mexer): 1401 passaram, 0 falharam.
- **Roteiros, sem rodar:** a sintaxe dos 14 roteiros tocados pelo `Parser.ParseFile` (sem erros), BOM e CRLF em todos.
  Teste seco das guardas (o parser tira dos roteiros só a lista e as funções, ou o bloco da guarda do `race-launch`):
  28 casos, todos certos. A pasta real, em maiúsculas, com barra, dentro dela e `OneDrive\Documents` são recusadas;
  `PitWallHUD-old`, a temporária e o vazio passam; o relativo vale pela pasta do PowerShell; no `race-launch`, um drive
  que o PowerShell não conhece é recusado e a temporária com barra passa sem a barra.

## Na tela, quando rodar
- O `dry-check.ps1` de todos os roteiros.
- Um roteiro que abre o app (por exemplo, `robustness.ps1`, ou o app com as quatro variáveis e `--debug`): ele sobe, e
  o log do dia tem "Atualização automática desligada: a pasta de dados não é a padrão (PITWALL_DATA_DIR…".

## Fora do escopo (propostas)
- O `special-cases.ps1` e o `backup-profiles-updates.ps1` têm o mesmo `IsRealData` com o `[IO.Path]::GetFullPath` do
  caminho digitado; a mesma troca vale para eles.
- O `perf.ps1 -PrepareOnly` com um caminho que o PowerShell não resolve: o `GetUnresolvedProviderPathFromPSPath` dá
  erro e a conferência da pasta real roda com o caminho vazio. Ali só se gravam arquivos (não abre o app), mas a
  mesma recusa do `race-launch.ps1` fecha isso.
- No Sobre, numa pasta de teste, a chave "Atualizar automaticamente" continua mostrando a opção salva, embora ela não
  aja. Uma linha explicando pediria texto novo nos três idiomas; como só aparece no ambiente de teste, ficou de fora.
- Os arquivos dos agentes (`.claude/agents/desenvolvedor.md`, `testador.md`, `revisor.md`, `auditor.md`) ainda citam
  só três variáveis.

(A primeira e a última destas entraram na revisão 1, abaixo.)

## Revisão 1 (NÃO APROVADO: 3 DEVE, 2 NIT e o ponto 6), num commit à parte
- **DEVE 1, a `main` na branch.** `git merge main` (94fe27e, o registro da auditoria), com os conflitos do roadmap e
  das decisões resolvidos aqui: vale a versão da `main`; a caixa L.26 e a proposta do `IsRealData` ("Vai para o item 2
  … (L.26; decisão 14)") marcadas como feitas; na decisão do `PITWALL_UPDATE_URL`, o "A fazer (item 2 …)" virou os
  lugares onde ela se reflete; a linha desta branch ficou só com os detalhes da implementação.
- **DEVE 2, o ponto e o espaço no fim da pasta.** O `GetUnresolvedProviderPathFromPSPath` mantém o ponto e o espaço do
  fim (`…\PitWallHUD.`), e o Windows os tira ao criar a pasta: o `race-launch.ps1` e o `FullPath` do `app-screens.ps1`
  e do `activation.ps1` deixavam passar a pasta real assim. Agora o caminho resolvido passa pelo `[IO.Path]::GetFullPath`
  (que normaliza como o Windows) e pelo `.TrimEnd('\')`; o app abre com esse caminho já normalizado.
- **Ponto 6:** o `special-cases.ps1` e o `backup-profiles-updates.ps1` ganharam o mesmo `FullPath` e o mesmo
  `IsRealData`: as quatro guardas ficaram iguais (um caminho que não dá para resolver é recusado, e a mensagem diz
  isso).
- **DEVE 3:** o `PITWALL_UPDATE_URL=http://127.0.0.1:1/releases` (ou o servidor de releases falso) no ambiente de teste
  dos quatro papéis (`testador.md`, `desenvolvedor.md`, `revisor.md`, `auditor.md`); o resto dos agentes fica para a
  L.27.
- **NIT 1:** no hook, a porta das duas variáveis vai de 1 a 65535, sem zero à esquerda (`RE_LOCAL_URL`); um `:99999`
  fazia o `Uri.TryCreate` do app falhar e ele cair no GitHub ou na produção.
- **NIT 2:** o `exit-test.ps1` sem o app aberto (o `race-launch.ps1` recusou, ou o app fechou sozinho) diz isso numa
  linha com "ERRO" e não chama o `CloseMainWindow` num processo nulo.
- **Conferido:**
  - **Teste seco das guardas:** 72 casos certos nas quatro guardas e no `race-launch` (novos: `PitWallHUD.`,
    `PitWallHUD ` com espaço, `PitWallHUD.\`, `PitWallHUD.\logs`, o relativo `.\PitWallHUD.` e, no `race-launch`, a
    temporária com ponto no fim já normalizada). Nos roteiros do `d53edd2`, o mesmo teste dá 18 falhas: os casos com
    ponto e espaço no fim e, no `special-cases` e no `backup-profiles-updates`, o relativo resolvido pela pasta do
    processo.
  - A sintaxe dos 6 roteiros tocados pelo `Parser.ParseFile`; BOM e CRLF em todos.
  - **Bateria do hook**, com 7 sondas novas na v18 (5 negam: a porta 99999 nas duas variáveis, a 65536, a 0 e a 99999
    pelo PowerShell; 2 perguntam: a 65535 nas duas e a 9999 com `localhost`): bateria nova no hook novo, 1433
    passaram e 0 falharam; no hook da `main` (94fe27e), 1411 passaram e 22 falharam (as 22 negações da v18).
  - `dotnet build`: 0 avisos. `dotnet test` verde, os mesmos números de antes (nenhum `.cs` mudou): Core 557,
    Settings 292, Overlays 425, Connectors.IRacing 118, Online 82, Licensing 38, App 326, Recording 11.
    `dotnet format --include` nos 6 `.cs` da etapa: sem mudanças.
- **A proposta que entrou na etapa (pedido do Orquestrador depois da revisão 1):** o `FullPath` do `map-shot.ps1` e do
  `startup-failure.ps1` e o `perf.ps1 -PrepareOnly` também não normalizavam o ponto e o espaço do fim. No
  `-PrepareOnly` isso pesava: `-PrepareOnly …\PitWallHUD. -Force` gravaria o `settings.json` e o perfil na pasta real.
  - Os três ganharam a mesma normalização (`[IO.Path]::GetFullPath` depois de resolver, mais `.TrimEnd('\')`). O
    `map-shot.ps1` e o `startup-failure.ps1` ficam com o mesmo `FullPath` das quatro guardas; o `startup-failure.ps1`
    abre o app com o caminho já normalizado. O `-PrepareOnly` também recusa um caminho que o PowerShell não resolve
    (antes, a exceção deixava a conferência rodar com o caminho vazio).
  - Os outros roteiros de `tools/qa` não recebem pasta de dados de fora: usam pastas temporárias próprias. Com isso,
    toda guarda da pasta real em `tools/qa` normaliza o caminho: as quatro iguais, mais o `map-shot`, o
    `startup-failure`, o `race-launch` e o `perf -PrepareOnly`.
  - **Teste seco:** 111 casos certos (os 72 de antes, mais 15 do `map-shot`, 15 do `startup-failure` e 9 do
    `-PrepareOnly`, todos com os casos de ponto e espaço no fim). Nos roteiros do `22fd1a8`, os três falham nos casos com
    ponto e espaço no fim, e o `-PrepareOnly` estoura num drive que o PowerShell não conhece.
  - A sintaxe dos 3 pelo `Parser.ParseFile`; BOM e CRLF em todos.
