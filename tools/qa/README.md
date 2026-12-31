# Roteiros de teste na tela (`tools/qa`)

Scripts PowerShell 5.1 que abrem o app de verdade (build Debug ou Release) e conferem comportamento, desempenho e
robustez sem o jogo, com o `tools/SdkSimulator` quando precisam de telemetria. Complementam os testes unitários
(`dotnet test`) e o checklist de `docs/10-testes-qualidade.md`.

## Regras (todas já embutidas nos scripts)
- **O ambiente de teste são três variáveis, definidas no mesmo bloco que abre o app** (e tiradas logo depois):
  `PITWALL_DATA_DIR=<pasta temporária nova>`, `PITWALL_UPDATE_URL=http://127.0.0.1:1/releases` e
  `PITWALL_SDK_SUFFIX=-sim` (o `race-launch.ps1`, da corrida de conferência, define as duas primeiras e deixa o `-sim`
  de fora). O hook nega o app sem as três. Cada uma está explicada abaixo.
- **Nunca abrem o app na pasta real** (`OneDrive\Documentos\PitWallHUD`, que só se lê em `logs\`): cada um cria uma
  pasta temporária nova e a aponta com `PITWALL_DATA_DIR`, e apaga no fim. Abrir o app grava o "último uso" do
  perfil e o log do dia. Fotos com o layout real exigem copiar o `settings.json` e `profiles\` da pasta real para a
  temporária: só o Guilherme faz essa cópia, no terminal dele.
- **Sem servidor de apoio**: desde o GR-020.2 o app não tem servidor (licença, feedback e mural saíram), e a variável
  do endereço da API saiu dos roteiros e da trava no GR-020.8. Em 2026-10-10 um roteiro antigo enviou um feedback de
  teste de verdade: antes de reaproveitar um script antigo, procurar nele "Enviar", "Ativar", "Perdeu" e "claim".
- **`PITWALL_UPDATE_URL` na porta morta** (`http://127.0.0.1:1/releases`) ou no servidor de releases falso do
  `backup-profiles-updates.ps1` (127.0.0.1, porta livre): sem ela, o app procura atualizações no repositório público
  e, achando uma versão maior, baixaria e abriria o instalador por cima do app de verdade do PC (auditoria geral de
  2026-11-23). O app também não se atualiza sozinho fora da pasta de dados padrão (o log diz "Atualização
  automática desligada"); o "Verificar atualizações" do Sobre continua, contra o endereço desta variável.
- **No build Release, o `PITWALL_UPDATE_URL` só vale com HTTPS ou loopback** (decisão 15 da auditoria de 2026-11-27,
  `docs/01` › Distribuição e atualização): um `http://` de outra máquina é ignorado (o log diz "… ignorada") e o app
  usa a porta morta (`http://127.0.0.1:1/`), nunca a produção (decisão do Guilherme de 2026-11-28). Um valor que nem é
  endereço também vai para a porta morta, em Debug e em Release; sem a variável, o app fala com a produção. Os endereços destes roteiros são todos `127.0.0.1` e valem nos dois builds.
- **`PITWALL_UPDATE_KEY`, só nos casos de assinatura do instalador** (L.30): a chave pública de uma chave de TESTE
  gerada na hora pelo `InstallerTool installer-keygen` numa pasta temporária, que o build Debug aceita a mais na
  assinatura do instalador (o Release ignora a variável). Nos outros roteiros ela não vai ao app. A chave privada do
  instalador de verdade nunca é usada nos testes.
- **`PITWALL_SDK_SUFFIX=-sim`**: a memória compartilhada do simulador, nunca a do jogo.
- **Abortam se o `iRacingSim64DX11` estiver aberto**: overlays por cima do jogo atrapalham quem está pilotando. A
  exceção é a corrida de conferência (abaixo).
- **Compilam o que abrem, na configuração pedida, antes de abrir** (L.37, decisão 1 da auditoria de 2026-11-27): o
  app e, quando usam, o `SdkSimulator` (`dotnet build -c $Config`, como o `game-screen.ps1`); se o build falhar, saem
  com "RESULTADO: FALHOU (build)" sem abrir nada. Em 27/11 o `perf.ps1` mediu o Release de 15/11, que recusou o perfil
  de hoje e abriu o padrão (só o Standings). Ainda não compilam (conferem que o `.exe` existe e param): o
  `app-screens.ps1`, o `backup-profiles-updates.ps1` e o `special-cases.ps1`; o `smoke-publish.ps1`
  abre o app publicado, e o `update-e2e.ps1`, o instalado pelo instalador de verdade dentro do Windows Sandbox. O `QaScriptsTests` confere os que compilam, que todo roteiro que abre o app define as
  três variáveis e que nenhum define mais a da API.
- **Um teste de tela por vez**, e só depois do "pode rodar" do Guilherme: o app só abre uma cópia e a memória `-sim`
  é única. O app sempre abre janela.
- **Smart App Control**: neste PC ele liga e desliga, e ligado barra DLL recém-compilada. Conferir antes:
  `HKLM\SYSTEM\CurrentControlSet\Control\CI\Policy`, valor `VerifiedAndReputablePolicyState` (0 desligado,
  1 ligado, 2 avaliação). Se o app sumir na abertura, olhar o log de eventos (".NET Runtime" e
  `Microsoft-Windows-CodeIntegrity/Operational`, ids 3033/3077) antes de suspeitar do código.
- Arquivos `.ps1` com acentos precisam de **UTF-8 com BOM** (o PowerShell 5.1 lê sem BOM como ANSI). A ferramenta
  Write do Claude Code grava sem BOM: depois de criar um `.ps1`, rodar `tools\qa\ensure-bom.ps1`; o teste
  `PowerShellEncodingTests` cobra.
- Rodar com `powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\<script>.ps1 ...` (pela ferramenta Bash do
  Claude Code a política de execução é `Restricted`). O `-Root` padrão é a raiz do repositório. Num script com
  `[Parameter(...)]` (avançado, como o `race-launch.ps1`), o `$PSScriptRoot` sai vazio nos padrões do `param()`
  quando ele roda com `-File` no PowerShell 5.1: calcular o `-Root` no corpo, quando vier vazio.
- Todo roteiro novo vai para esta pasta: os de fora do repositório o Windows apaga (veja "Roteiros perdidos").

## Corrida de conferência (a exceção)
O Guilherme corre no iRacing; o Claude abre os scripts depois do "pode rodar", mede e tira prints. Roda **com o jogo
aberto e sem `-sim`**, de propósito; a pasta de dados continua temporária, e as atualizações
(`PITWALL_UPDATE_URL`) continuam na porta 1.
1. Build **Release**: é o caminho da medição, com CPU e memória como o usuário vê, e o padrão do `race-launch.ps1`
   (o `perf.ps1` também mede em Release). Desde a L.37 o `race-launch.ps1` compila o app sozinho antes de abrir e diz
   na primeira linha o commit e a data do `PitWallHUD.dll`; rodar antes de entrar no carro, porque o build leva uns
   segundos de CPU. A medição em Debug (`-Config
   Debug`) não vale. Conferir em qual monitor
   está a janela do jogo, que precisa estar sem bordas (em tela cheia exclusiva o print sai preto).
2. Pasta de teste com o perfil "tudo ligado" (o mesmo do `perf.ps1 -Profile all`, com `sectors`), "Mostrar em" com
   as três sessões, o Radar em "Aparecer: sempre" e sons de alerta desligados:
   `powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\perf.ps1 -PrepareOnly <pasta temporária> -InputsSplit`
   (sem `-InputsSplit`, o Inputs fica junto). Só grava `settings.json` e `profiles\Padrão.json`: não abre o app nem
   o simulador, não define variáveis de ambiente, não apaga a pasta e pode rodar com o jogo aberto. Os 9 overlays
   ligados com todas as colunas e opções, "Mostrar em" com Treino, Quali e Corrida (`"showIn": "Practice, Qualify,
   Race"`, versão 5 do perfil desde a L.19) e o Radar sempre (`"radar": { "appear": "Always" }`), som do Combustível e do Radar
   desligados, Mapa nos padrões (próximas curvas, redonda, 400 m, borda ligada), introdução feita, atualização
   automática desligada e janela principal não minimizada (quem minimiza é o `race-launch.ps1`). Recusa a pasta de
   dados real (e o que estiver dentro dela) e uma pasta que já tenha `settings.json` ou `profiles\Padrão.json`, a não
   ser com `-Force`. `-TableHz`, `-ClassTop`, `-DefaultColumns` e `-Overlays` também valem aqui.
3. `race-launch.ps1 -Data <pasta>`: compila e abre o build Release (`-Config Release`, o padrão) com `--debug` e
   `PITWALL_MEMLOG=30`, liga "Gravar", fecha o painel (a gravação continua) e minimiza. Se o build falhar, diz
   "RESULTADO: FALHOU (build)" e não abre nada. Antes do build, recusa uma pasta que já tenha um `.bad` (de uma abertura
   anterior: o perfil pode ter virado o padrão) e, se o app recusar um arquivo ao abrir (um `.bad` novo, com o `[WRN]`
   no log), fecha o app de teste. Um `.bad` de perfil dá "perfil recusado: o app abriu o padrão"; o de outro arquivo
   (o `settings.json.bad`, por exemplo), "arquivo recusado"; os dois terminam em "RESULTADO: FALHOU (...)". Recusa a pasta de dados real (e o que estiver dentro dela), como o `-PrepareOnly`, e
   um `-Data` que o PowerShell não consegue resolver (sem a pasta, o app abriria na real).
   **Os primeiros 10 min sem gravação** (decisão do Guilherme de 2026-11-28: a meta da regra 6 vale para o app como o
   usuário o usa, sem gravação): com `-RecordAfter 600`, o padrão, o roteiro minimiza o painel de diagnóstico (minimizado
   ele não atualiza nada) e a janela principal, espera os 600 s e só então aperta "Gravar" pelo UI Automation e fecha o
   painel, sem mouse, sem teclado e sem tirar o foco do jogo. Ele fica rodando até lá: abrir em segundo plano e o
   `race-shots.ps1` junto. `-RecordAfter 0` liga na hora, como antes (o `exit-test.ps1`). Se o "Gravar" não pegar com
   o painel minimizado, o roteiro diz e a gravação é ligada à mão (Ctrl+Shift+D › Gravar). O roteiro registra a
   janela da frente antes de apertar "Gravar" e depois de fechar o painel ("foco: o mesmo…"), e um painel que não
   fecha vira aviso, sem derrubar o roteiro. **O trecho sem gravação tem o painel de diagnóstico aberto e minimizado:
   um pouco mais pesado que o app do usuário; um FALHOU por pouco na memória se compara com o `perf.ps1` sem `-Record`
   antes de concluir** (na L.35 no simulador, a folga na memória era de 8 MB). O `record-after.ps1` confere tudo isso
   em uns 2 min, sem o jogo.
4. `race-shots.ps1 -Out <pasta>\prints -Data <pasta>`: print a cada 20 s com CPU (de todos os núcleos e de um núcleo)
   e memória em `uso.csv`. Com `-Data` (a mesma pasta do `race-launch.ps1`), a coluna `gravando` diz se já há um
   `.pwrec`, o status traz a média do trecho sem gravação e o fim dá as médias dos dois trechos: o sem gravação com
   PASSOU/FALHOU contra a regra 6 (CPU média < 10 % de um núcleo, memória privada média < 80 MB) e o com gravação à
   parte, sem meta. Espera o PitWall HUD abrir até `-AppWaitMin` min (padrão 5) e, sem ele, sai sem veredito: pode
   abrir junto com o `race-launch.ps1`, que ainda compila. Não para quando o jogo fecha (teste de reconexão): termina
   quando o app fecha (depois de ter aberto) ou 10 min depois do jogo fechado (`-ClosedGraceMin`). O log do app é
   acompanhado ao vivo.
5. No fim: fechar o app e o `race-shots.ps1`; a gravação `.pwrec` é o caminho dos dados do jogo para os agentes.
   Prints, gravação e pasta são apagados se o Guilherme pedir.
6. **A S2** (decisões 28 e 29 da auditoria de 2026-11-27; não conta para a medição): **perfil novo no padrão de
   fábrica**, para a Estratégia e o Planejador do Combustível e a troca de perfil por carro. Pasta temporária nova,
   outra que não a da S1:
   `powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\perf.ps1 -PrepareOnly <pasta da S2> -Profile default`
   e depois
   `powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\race-launch.ps1 -Data <pasta da S2>`
   (com o `race-shots.ps1 -Data <pasta da S2>` junto, só para os prints). O `-Profile default` no `-PrepareOnly` grava
   só o `settings.json` (introdução feita, para o app abrir direto na janela principal, que o `race-launch.ps1`
   procura; atualização automática desligada; janela não minimizada) e **nenhum perfil**: o app cria o padrão de
   fábrica ao abrir, na escala da tela dos overlays (`docs/05` §5.23; "Na tela do jogo", com o jogo aberto, a tela
   do jogo), e o grava em `profiles\Padrão.json`. Recusa uma pasta que já tenha perfil, mesmo com `-Force` (o roteiro
   não apaga nada). O padrão de fábrica nasce **só com o Standings ligado** (os pacotes são da introdução) e com o
   "Aviso sonoro" do Combustível e do Radar **desligado**: os sons são do perfil, não do `settings.json`, e se ligam à
   mão na janela do app no começo da S2.
   Desde o GR-020.2 não há licença: o `-License` do `perf.ps1` saiu, e com ele o `-Config Debug` da S2, que só existia
   porque a licença de apoiador de teste só valia no Debug.

## Ensaio da atualização no Windows Sandbox (L.41)
A atualização de ponta a ponta com o instalador de verdade (decisão 27 da auditoria de 2026-11-27; decisões do
Guilherme de 2026-11-28 em `docs/decisoes.md`). **Nunca no PC**: o instalador usa o mesmo AppId, a mesma pasta
(`%LOCALAPPDATA%\Programs\PitWall HUD`) e o mesmo mutex do app de verdade, e o app reaberto pelo instalador poderia
não herdar as variáveis de teste. O `-Inside` recusa rodar fora do usuário do Sandbox (`WDAGUtilityAccount`).
Os instaladores são o 0.0.90 e o 0.0.91 (abaixo de qualquer release: o app só pega versão maior), assinados com uma
chave Ed25519 de **teste** gerada na hora, num worktree **descartável** (em `--detach`, sem branch) em que só a linha
da pública de produção do `InstallerKeys.cs` vira a de teste. Esse worktree nunca é commitado nem enviado e sai no
`-Cleanup`; a main e o build Release de verdade não mudam.

1. **Ligar o Windows Sandbox, uma vez** (Guilherme, num PowerShell **como administrador**; pede reiniciar):
   `Enable-WindowsOptionalFeature -Online -FeatureName Containers-DisposableClientVM -All`. Depois do reinício, o
   `C:\Windows\System32\WindowsSandbox.exe` existe.
2. **Preparar** (no PC, não abre nada):
   `powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\update-e2e.ps1 -Prepare "$env:TEMP\pw-ensaio-l41"`.
   A pasta tem de ser nova, fora do OneDrive, de repositórios, de `pw-wt` e de `%LOCALAPPDATA%\PitWallHUD*`. Ele
   cria `repo\` (o worktree descartável, no `-Commit`, padrão `HEAD`), `chaves\` (a privada de teste fica só no
   arquivo, nunca aparece; a pública vai para `publica-teste.txt`), troca a linha, confere com o
   `InstallerTool installer-check` e imprime os dois comandos do passo 3.
3. **Os dois publish** (Guilherme, num PowerShell dele: o hook nega o `publish.ps1` aos agentes), nesta ordem, com
   os caminhos que o `-Prepare` imprimiu: `powershell -NoProfile -ExecutionPolicy Bypass -Command "&
   '...\repo\build\publish.ps1' -Version 0.0.90 -Thumbprint '' -InstallerKey '...\chaves\instalador-teste.key'"` e o
   mesmo com `-Version 0.0.91 -SkipTests`. O `-Thumbprint ''` desliga o Authenticode, mesmo com um
   `PITWALL_SIGN_THUMBPRINT` no terminal: o instalador de teste nunca é assinado com o certificado de verdade nem vai
   à rede pelo timestamp. Vai pelo `-Command` porque o PowerShell 5.1 some com o `""` passado ao `powershell -File`,
   que recusaria o `-Thumbprint` sem valor (conferido em 28/11).
4. **Empacotar** (no PC, não abre nada; recusa com o iRacing aberto no PC): `... update-e2e.ps1 -Pack "$env:TEMP\pw-ensaio-l41"`. Confere o SHA-256 e o
   `.sig` (com a pública de teste) dos dois instaladores, monta `entrada\` (os instaladores, os negativos, o roteiro
   e o `Strings.resx`) e escreve `ensaio.wsb` e `ensaio-automatico.wsb`: `entrada\` só leitura em `C:\ensaio\entrada`,
   `saida\` gravável em `C:\ensaio\saida`, `<Networking>Disable</Networking>`, área de transferência, impressora,
   microfone e câmera desligados. Os negativos são o instalador real da 0.0.91 servido como 0.0.92 (`.sha256` da
   0.0.90), 0.0.93 (`.sig` de outra chave de teste) e 0.0.94 (sem `.sig`). `-Network` liga a rede no `.wsb`: é o
   plano B, só com decisão do Guilherme.
5. **Rodar** (Guilherme, dois cliques no `ensaio.wsb`, com o "pode rodar" e com o iRacing fechado no PC: a checagem
   dentro do Sandbox não enxerga o PC): o Sandbox abre e o roteiro começa
   sozinho (`-Inside -Part update`), num PowerShell que fica aberto no fim. Não mexer no Sandbox enquanto roda (o UI
   Automation clica nos botões do Sobre). Uns 5 a 10 min. O resultado fica em `saida\resultado-update.txt`, com um
   PASSOU ou FALHOU por passo e o RESULTADO no fim; no primeiro FALHOU ele para. Junto: `fotos-update\`,
   `logs-update\` (o log do app), `setup-0.0.90-update.log` (o do Inno Setup), `servidor-update.log` (os pedidos) e
   `dados-antes\`/`dados-depois\`. Fechar o Sandbox apaga tudo dentro dele.
6. **Opcional, a atualização automática** (num Sandbox novo, `ensaio-automatico.wsb`): sem `PITWALL_DATA_DIR`, na
   pasta padrão do usuário do Sandbox, com "Atualizar automaticamente" ligado; a 1ª procura é 1 min depois de abrir;
   o roteiro fecha o app pelo X e confere que a 0.0.91 foi instalada sem janelas e sem abrir o app de novo.
   Resultado em `saida\resultado-auto.txt`.
7. **Limpar** (no PC, com o Sandbox fechado): `... update-e2e.ps1 -Cleanup "$env:TEMP\pw-ensaio-l41"`. Desfaz a
   troca, remove o worktree descartável (`git worktree remove`, sem `--force`: com outra mudança nele, para e não
   apaga nada) e o registro, e apaga a pasta do ensaio, só se ela tem a marca `.pw-ensaio-l41` do `-Prepare`.
   Neste PC, o `git worktree remove` às vezes apaga a pasta do worktree mas não o registro em `.git\worktrees\<nome>`
   ("Permission denied", 28/11). Com a pasta já fora, isso é AVISO e não erro: o roteiro apaga a pasta do ensaio e
   imprime o comando para o Guilherme limpar o registro, com o nome certo:
   `attrib -R -P "<...>\.git\worktrees\<nome>\*" /S /D; Remove-Item -Recurse -Force "<...>\.git\worktrees\<nome>"`.
   Também segue sem erro quando o worktree descartável já não existe (um `-Cleanup` repetido depois de um
   interrompido). Nesse caso, um registro que sobrou é achado pelo `gitdir` dele, ou, quando o `gitdir` já sumiu, por
   um nome `repo`/`repoN` sem `gitdir`. Uma pasta `repo\` que existe sem ser worktree registrado para tudo, sem apagar.

Se o servidor em 127.0.0.1 não responder com a rede desligada, o resultado diz isso no primeiro passo; o plano B
(`-Pack -Network`: a rede do Sandbox ligada, com as três variáveis e o servidor do roteiro) só com
decisão do Guilherme. O roteiro nunca clica em "Ver novidades", "Abrir a página de download", "Atualizar
automaticamente", "Abrir pasta" nem em nada com Enviar, Ativar, Perdeu ou claim; "Baixar e instalar" e "Instalar
agora" só depois de conferir que todo link da release é do servidor do roteiro.

## Medição de desempenho (L.35)
O comando fixo (decisão 26 da auditoria de 2026-11-27), com o "pode rodar", sem o jogo:
```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\perf.ps1 -Profile all -InputsSplit -Drivers 32 -Seconds 600 -YamlEvery 5
```
Mais duas rodadas, uma de cada vez: a mesma com `-Drivers 60` (o pior caso, sem meta: só registrado) e a mesma com
`-Record` (a gravação ligada: o custo dela, sem meta, pela decisão do Guilherme de 2026-11-28 de que a meta vale sem
gravação). Cada uma leva uns 12 min (o build, 20 s de
aquecimento e 10 min de amostras). O `perf.ps1`:
- compila o app e o `SdkSimulator` no `-Config` (Release por padrão) e diz na primeira linha o commit (com "mudanças
  não commitadas", se houver) e a data do `PitWallHUD.dll`;
- conta em cada amostra as janelas de overlay visíveis do app (coluna `overlays`, "visíveis/esperadas"): 11 com o
  `-InputsSplit` (os 9, com o Inputs em 3 partes), 9 sem ele, o tamanho do `-Overlays` (mais 2 com o Inputs separado)
  ou 1 no `-Profile default`; a amostra com menos fica marcada com `<<` e reprova;
- antes de apagar a pasta, procura `.bad`: um perfil recusado dá "perfil recusado: o app abriu o padrão" e reprova;
- com `-Record`, diz o tamanho do `.pwrec` (sem gravação, reprova);
- no resumo, a linha "regra 6": CPU **média** abaixo de 10 % de um núcleo e memória privada (conjunto de trabalho
  privado) **média** abaixo de 80 MB, cada uma com PASSOU ou FALHOU, e as máximas junto, só como informação
  (`docs/01` §Desempenho). Com mais de 32 carros ou com `-Record`, "SEM META" (não conta no resultado). Numa configuração mais leve que a da regra (menos
  carros, menos overlays ligados, o perfil padrão, `-Config Debug`, `-DefaultColumns`, um `-ClassTop` menor ou
  `-TableHz` abaixo de 10), o veredito sai com o aviso de que não prova a meta, dizendo o quê;
- termina em "RESULTADO: PASSOU" ou "RESULTADO: FALHOU (<motivos>)".

## Dicas
- Caixa de mensagem do Win32 (`#32770`, por exemplo o aviso de falha na abertura): o UI Automation não enxerga o
  texto nem o OK, e `WM_COMMAND IDOK` não fecha; só `PostMessage(h, WM_CLOSE)` fecha (`startup-failure.ps1`). O
  texto só pela foto.
- Fim de corrida (consumo salvo do planejador): o `SdkSimulator` mostra a bandeirada aos 2700 s de sessão, cerca de
  135 s reais a 20×.
- `-MapJson` (`map-shot.ps1`) e `-ProfileExtra` (`overlay-shot.ps1`) chamados de dentro do PowerShell 5.1 por
  `powershell -File ...`: a passagem para o processo filho tira as aspas duplas de dentro do argumento. O app recebe
  um JSON inválido, descarta o perfil e cria um novo sem o overlay ligado, e o roteiro diz "overlay map não
  encontrado" (ou "overlay <nome> não encontrado") (aconteceu três vezes em 2026-11-15). No PowerShell 5.1, escape cada aspa dupla com barra:
  `-MapJson '\"view\": \"NextTurns\", \"shape\": \"Round\"'`. Pelo Git Bash, as aspas simples bastam:
  `-MapJson '"view": "NextTurns", "shape": "Round"'`. Num PowerShell 7.3 ou mais novo, a barra sobraria no JSON.
- Perfil de CPU: `%USERPROFILE%\.dotnet\tools\dotnet-trace.exe collect -p <pid> --duration 00:00:30 --format
  speedscope`; o JSON traz eventos de abrir e fechar por função, e somar as durações de cada `frame` (a função) dá o
  tempo de cada uma.

## Scripts
| Script | O que confere |
|---|---|
| `perf.ps1` | CPU (% de todos os núcleos e % de um núcleo, a medida da meta: < 10 %) e memória privada com o simulador: `-Profile all` (9 overlays, todas as colunas e opções) ou `default`; `-InputsSplit` (Inputs separado em 3 janelas); `-Drivers N` carros; `-Record` liga a gravação; `-Seconds`, `-Every`, `-Config`; `-YamlEvery 5` reenvia o SessionInfo a cada 5 s, como o jogo. Compila o app e o simulador antes, diz o commit e a data do `PitWallHUD.dll`, conta os overlays visíveis em cada amostra, reprova com um `.bad` na pasta e dá PASSOU/FALHOU contra a regra 6 pelas médias (L.37; "Medição de desempenho", acima). O log do app traz heap, alocação e coletas a cada 30 s (`PITWALL_MEMLOG`). `-PrepareOnly <pasta>` só grava a pasta de teste da corrida de conferência (a S1: perfil "tudo ligado", sons desligados; com `-Profile default`, a S2: só o `settings.json`, sem perfil, que o app cria de fábrica) e sai, sem abrir nada; `-Force` sobrescreve. |
| `robustness.ps1` | Abertura com dados em situações ruins: JSON corrompido, perfil corrompido, `settings.json` preso por outro programa, `settings.json` como pasta, pasta de dados numa unidade inexistente. |
| `startup-failure.ps1` | O aviso de falha na abertura (arquivo preso ou `-Data` inacessível): fotografa a caixa, fecha com `WM_CLOSE` e confere a saída com código 1. |
| `storage-notices.ps1` | L.29, um app por caso, `-Case` (padrão `all`): `newer` (`settings.json` e dois perfis no esquema 99, um com um valor que esta versão não entende: a faixa "Algumas configurações foram salvas por uma versão mais nova…" com os nomes dos arquivos, nenhum arquivo muda, nem com o app aberto nem depois, e nenhum `.bad`), `locked` (o perfil ativo preso só para leitura na abertura: o app abre, sem caixa de aviso, com a faixa "Não deu para salvar as configurações…", o arquivo como estava, sem `.tmp`, e a linha "Não deu para gravar" no log; o passo de mudar uma opção e ver a faixa sumir é manual) e `migration` (`settings.json` v1 e perfil v4: as cópias `settings.v1.json` e `profiles\Padrão.v4.json` em `backups\antes-da-migracao`, iguais aos originais). Lê a janela pelo UI Automation (as faixas pelo `AutomationId` dos textos delas: `SaveFailedNotice`, `NewerVersionNotice` e os `…Note`/`…Files`; a `Border` não entra na árvore), sem mouse, teclado nem clique; fotos da janela principal em `-S` (`storage-*`). PASSOU/FALHOU por passo. |
| `edit-mode.ps1` | Modo edição sem o jogo: fundo só no monitor com overlays, arrasto com guia (o Standings gruda no Relative), setas, Ctrl+Z, "Padrão" e as posições salvas no perfil. Depois da foto da grade, lista cada overlay (o corpo, sem a margem do modo edição: x, y, largura e altura em pixels físicos e lógicos) e os pares que se cruzam, com a área; num perfil novo são as posições padrão com os tamanhos reais, e sobreposição numa tela de 1920×1080 lógicos ou mais é falha (`docs/04`, "Posições padrão"). `-OnlyGrid` para depois da lista e entra no modo edição pelo botão da janela principal (UI Automation), sem mouse nem teclado; a escala dos 9 overlays é a de um perfil novo na tela dos overlays (a regra de 2026-11-27, `docs/05` §5.23: 85 % × altura lógica ÷ 1080, com o piso e o teto de 100 %; a mesma do "Padrão") e `-Scale 0.9` (de 0.5 a 1.15, no passo de 0.05) grava outra; `-Pack Minimal`, `Essential` ou `Complete` liga só os overlays do pacote (os outros ficam como fantasmas e não contam nas sobreposições) e grava o pacote no perfil, e o `Complete` grava também o "tudo ligado" de `pack-complete.json` (o `OverlayPacksTests` confere que bate com o código). `-Monitor 2` ou `-Monitor 1920x1080` (L.20) escolhe a tela dos overlays sem trocar a principal do Windows: o número é o da lista do app (a principal é a Tela 1, as outras da esquerda para a direita) e o tamanho precisa ser de uma tela só; vai para o `settings.json` da pasta temporária, e as fotos, a lista, a conta das sobreposições e a conferência "fora da área útil da tela dos overlays" passam a ser dessa tela. A escala é a de um perfil novo nessa tela, ou a do `-Scale`. Com escala do Windows acima de 100 % (L.34), o passo das setas e a atração das guias entram vezes a escala da tela, e o fundo do modo edição tem de ter o retângulo exato da tela. O corpo de cada overlay é medido pelo conteúdo dele, pelo UI Automation (o elemento `Custom` de dentro); a janela menos a margem do modo edição fica só para o fantasma, que não tem esse elemento (com escala não inteira a margem da direita não é a da esquerda: a 125 %, 17 e 18 pixels). `-Cross` (com `-Monitor` numa tela que não é a principal, sem `-OnlyGrid`; **usa o mouse**): no fim, arrasta o Standings para a principal e de volta e confere a tela e a escala da janela, o tamanho lógico igual com 2 px mais 2 % de folga (o conteúdo é medido de novo noutra escala), o corpo no cursor (até 8 lógicos de encaixe) e o fundo da principal do tamanho dela; depois deixa o Standings com 20 pixels sobre a divisa com a principal e confere que ele continua contado na tela dos overlays, a da maior parte (a etiqueta medida nela e a janela na escala dela). O encaixe é o do Standings no Relative; numa tela em que os dois nascem sobrepostos (a 1080p a 150 %), é o do Relative levado até a borda direita do Standings, para nada cruzar a divisa. Com `-Monitor`, a posição do Standings tem de ser salva na tela dos overlays. Desde a L.40 o `-Cross` vale com a tela dos overlays de qualquer lado da principal (à esquerda, à direita, acima ou abaixo; o lado sai da posição) e mede a piscada: em cada arrasto, a janela do Standings é amostrada a cada milissegundo e a etiqueta lida a cada passo do mouse, e reprova a escala da janela trocando mais de uma vez num sentido, a altura da janela mudando com o botão apertado ou mais de uma vez (a largura carrega a etiqueta), o tamanho lógico da etiqueta mudando e, depois de soltar, a janela fora da escala da tela com a maior parte do corpo; depois do "de volta", o Standings atravessa a divisa devagar até a principal e volta (a varredura da divisa), e as amostras ficam em `-S\arrasto-*.csv`. No fim, com a tela à esquerda ou à direita, o Delta encaixado na borda direita da tela da esquerda, com a etiqueta passando para a outra (o corpo numa tela e a janela na outra), e levado para dentro da tela da direita tem de terminar na escala dela, com o mesmo tamanho lógico. Fotos em `-S`. |
| `fake-game.ps1` | Jogo de mentira para o "Na tela do jogo" (L.20): abre uma janela "PitWallSimGame-sim" no meio da tela `-Monitor` (número da lista do app ou tamanho), que o conector acha no lugar da janela do jogo quando `PITWALL_SDK_SUFFIX=-sim`; fecha sozinha depois de `-Seconds` (padrão 600). Não abre o app nem o simulador; com o `SdkSimulator` em `-sim` aberto, o app vê o jogo "conectado" naquela tela. |
| `game-screen.ps1` | A pergunta da tela do jogo (L.20) com o `fake-game.ps1` na `-GameMonitor` (padrão 2; não pode ser a principal) e o `SdkSimulator` em `-sim`: o app com "Na tela do jogo" e Standings, Relative e Radar ("Mostrar em: sempre no carro") salvos na principal tem de mostrar a faixa "O jogo está na Tela N. Trazer os overlays para lá?" (foto da janela principal). Com `-Answer`, invoca "Trazer os overlays" (UI Automation, sem mouse nem teclado) e confere os três na tela do jogo (as janelas e as posições salvas no perfil), um backup `*-antes-da-tela.pwhud` e `gamePromptDone` no `settings.json` (fotos da janela e da tela do jogo). Antes, confere que a janela de mentira abriu e que o perfil do roteiro foi lido (sem "Perfil novo" no log). Na falha, guarda o log, o `settings.json`, o perfil e a saída da janela de mentira em `gamescreen-falha-<data>`, dentro de `-S`. Pasta temporária, porta 1, build Debug. Registra a escala de cada tela; entre telas com escalas diferentes (L.34), o vão até a borda vale vezes a escala nova ÷ antiga e o tamanho lógico tem de ficar o mesmo, com 2 px mais 2 % de folga (na tela com outra escala o conteúdo é medido de novo e muda uns pixels; na 1ª rodada a 125 %, de 778×270 para 783×266); o vão continua com 2 px de folga. |
| `set-scale.ps1` | Muda a escala do Windows da 1920×1080 que não é a principal (`-Monitor 1920x1080 -Scale 100\|125\|150`), para os testes de escala (L.34; combinado do Guilherme de 2026-11-27: o Orquestrador muda e volta a 100 % no fim). Usa a API da tela de Configurações (`DisplayConfigGetDeviceInfo`/`DisplayConfigSetDeviceInfo` com os tipos de DPI −3 e −4, P/Invoke próprio no `Add-Type`). Recusa a principal, qualquer outra tela, duas 1920×1080, escala fora de 100/125/150, o iRacing aberto e, desde a L.37 (decisão 14 da auditoria de 2026-11-27), o PitWall HUD, o `SdkSimulator` ou o `FakeUpdateServer` abertos, como o `dpi-scale.ps1`; o roteiro tem de ficar PerMonitorV2 (o retorno do `SetProcessDpiAwarenessContext` e o contexto da thread são conferidos) antes de ler as telas, ou para sem ler nem gravar; registra a escala antes e depois e confere lendo de novo (`GetDpiForMonitor`). Sai com 0 (feito, já estava ou `-WhatIf`; no `-SelfTest`, tudo passou), 1 (iRacing), 2 (recusado), 3 (monitor não achado), 4 (o Windows recusou), 5 (a escala lida depois não é a pedida: pare, não saia da conta nem reinicie), 6 (app, simulador ou servidor falso aberto), 7 (o roteiro não ficou PerMonitorV2) ou 8 (o `-SelfTest` falhou; antes da L.37 era o 1, o mesmo do iRacing). `-WhatIf` lê e diz o que faria; `-SelfTest` confere só as recusas (telas inventadas e listas de processos inventadas), sem ler nem mudar tela nenhuma. |
| `dpi-scale.ps1` | L.34, a escala do Windows a 125 % e a 150 % numa tela que não é a principal (`-Monitor`, padrão `1920x1080`), com as outras a 100 %. Lê e registra a escala de cada tela e para com aviso se a tela não está na `-ExpectScale 125` ou `150` (ou se outra tela não está a 100 %). `-Case` (padrão `all`, nesta ordem; vários com vírgula): `new-profile` (um perfil novo com a tela escalada como "Tela dos overlays" nasce a 100 %: o log "Perfil novo" e a escala no perfil), `grid` (`edit-mode.ps1 -OnlyGrid -Monitor` com o Mínimo, o Essencial e o Completo; com os overlays na escala de um perfil novo, a 125 % e a 150 % nenhum dos três pode se cobrir), `edit` (`edit-mode.ps1 -Monitor -Cross`; **usa o mouse e o teclado**), `bring` (`game-screen.ps1 -GameMonitor -Answer`: da principal para a tela escalada, o vão vezes a escala) `pages` (`app-screens.ps1 -Case pages -WindowMonitor`: as telas do app abertas na tela escalada, nos três idiomas) e `intro` (`app-screens.ps1 -Case intro -WindowMonitor`: a introdução na tela escalada, encolhida para caber, com a foto de cada passo; o `pages` e o `intro` movem o cursor, sem clicar). Chama os roteiros neste mesmo PowerShell, como o `run-all.ps1`; cada um tem a pasta temporária e as travas dele. Fotos e registros em `-S` (padrão `%TEMP%\pitwall-qa-shots\l34-<escala>`), uma pasta por caso; no fim, PASSOU/FALHOU por caso e o `RESULTADO`. |
| `inputs-split.ps1` | Inputs separado no modo edição: o inteiro some, as três partes aparecem lado a lado, arrastar os pedais salva só a posição deles, e "Juntos" traz o inteiro de volta. |
| `exit-test.ps1` | Sair com a gravação ligada: o processo tem de terminar sozinho. |
| `record-after.ps1` | A gravação ligada depois do trecho sem gravação (L.37, decisão do Guilherme de 2026-11-28), sem o jogo, em uns 2 min: prepara uma pasta temporária com o `perf.ps1 -PrepareOnly -InputsSplit`, abre o `SdkSimulator` em `-sim`, o `race-shots.ps1 -Data` (com `-GameProcess SdkSimulator`) em segundo plano e o `race-launch.ps1 -RecordAfter 30 -Config Debug` com o `PITWALL_SDK_SUFFIX=-sim`, como o `exit-test.ps1`. Confere: o "Gravar" pegou depois dos 30 s e o `.pwrec` apareceu, o painel fechou sem aviso, a janela da frente foi a mesma antes e depois, o `uso.csv` com linhas sem e com gravação e as duas médias do `race-shots.ps1`. Fecha tudo, apaga as pastas e termina em PASSOU/FALHOU por passo e no `RESULTADO`. Sem mouse nem teclado; o app abre janela. |
| `race-launch.ps1` | Corrida de conferência: compila e abre o app (Release por padrão, o caminho da medição; a medição em `-Config Debug` não vale) numa pasta de teste com `--debug`, liga a gravação depois de `-RecordAfter` s (padrão 600: os 10 min da medição sem gravação; `0` liga na hora), fecha o painel e minimiza. Diz o commit e a data do `PitWallHUD.dll`; recusa uma pasta com `.bad` e fecha o app se ele recusar o perfil ao abrir (L.37). |
| `race-shots.ps1` | Durante a corrida: print da janela do jogo a cada N s com CPU (do app também em % de um núcleo) e memória do app e do jogo; não clica nem muda o foco. Com `-Data <pasta>`, a coluna `gravando` e as médias do trecho sem gravação (com PASSOU/FALHOU contra a regra 6) e do trecho com gravação, à parte; só conta como gravando um `.pwrec` criado depois que o roteiro começou, e as médias deixam de fora os primeiros 20 s do app (o aquecimento, como o `perf.ps1`). Espera o PitWall HUD abrir até `-AppWaitMin` min (padrão 5) e, sem ele, sai sem veredito. `-GameProcess` (padrão `iRacingSim64DX11`) só para o `record-after.ps1`. |
| `overlay-shot.ps1` | Foto de um overlay (`-Overlay standings`, `-Drivers 32`, `-Wait 40`) com todas as colunas e carros, para conferir no olho a ordem das linhas e os formatos depois de alguns segundos de corrida no simulador. `-Speed N` (padrão 1) faz o simulador correr N vezes mais rápido: com `-Speed 10`, o Combustível chega à caixa de pit e o Delta à volta de referência sem esperar voltas em tempo real. `-Wait` continua em segundos de relógio, e a bandeirada vem aos 2700 s de sessão (2700 / N s de relógio). `-ShowIn` (padrão `"Practice, Qualify, Race"`, as três) muda as sessões marcadas no "Mostrar em" só do overlay da foto (L.19): `-Session Practice -ShowIn "Qualify, Race"` deixa o overlay escondido no treino, e o roteiro diz "overlay … não encontrado". `-RadarAppear` (padrão `Always`) muda o "Aparecer" do Radar com `-Overlay radar`: `-RadarAppear CarsApproaching` deixa o Radar aparecer só com carro chegando (L.16); sem ninguém perto na hora, ele está escondido e o roteiro diz "overlay radar não encontrado". Um `-ProfileExtra` com `"radar"` fica no lugar do bloco do `-RadarAppear` (ponha o `"appear"` nele). `-Session` (padrão `Race`; `Practice`, `Qualify` ou `Warmup`) passa o tipo da sessão ao simulador (`--session`), para as regras por sessão das tabelas (L.18). `-FactoryTables` deixa o Standings e o Relative com a configuração de fábrica, sem o bloco de todas as colunas e todos os carros; com `-ProfileExtra '"standings": { "bestOutsideRace": false }'` muda só um campo. Um `-ProfileExtra` com `"standings"` ou `"relative"` exige o `-FactoryTables`: sem ele, o perfil já traz esses blocos e o JSON ficaria com a chave repetida. |
| `map-shot.ps1` | Fotos do Mapa com o simulador a 4×: só o Mapa ligado, com as opções de `-MapJson` (ex.: `'"view": "NextTurns", "shape": "Round", "background": false'`); rajada com `-Burst`/`-EveryMs` para pegar o carro ao lado (entre 40 e 50 s de cada minuto); `-Tag` no nome das fotos. Com `-Replay <arquivo.pwrec>`, toca a gravação (`--replay`, em tempo real e do começo) sem o simulador; `-TrackMaps <pasta>` copia traçados gravados para a pasta temporária. Nenhum dos dois aceita a pasta de dados real. |
| `backup-profiles-updates.ps1` | Backup, perfis e atualização (build Debug; desde o GR-020.2 sem licença: os casos grátis × apoiador viraram um só, com o que era do apoiador, que agora vale para todos), um app por caso, `-Case` (padrão `all`, 10 casos; `backup`, `profiles` ou `updates` rodam o grupo). **Backup:** `backup-auto` (diário grava ao abrir; liga, desliga, "Ao fechar o app" e grava ao fechar pelo X). **Perfis** (refeitos na L.21 para o menu do seletor de perfil da barra de cima e a janelinha "Editar perfil…"; trazem a janela do app para a frente e **podem usar o mouse (um clique no seletor) e o teclado (o texto do Renomear), só como reserva**, quando o UI Automation não basta, e só com o app na frente; os dois são janelas próprias, um `Popup` e uma `Window`, e a busca do UI Automation parte da raiz, pelas janelas do processo do app; as ações do menu valem para o perfil ativo; o seletor se acha pelo nome "Perfil: <nome>")**:** `profiles` (com um perfil só o Excluir apagado; criar; renomear, com nome repetido e vazio, e Cancelar; duplicar; trocar pela lista do menu, que fecha; excluir o ativo com confirmação; sem limite: o 6º e o 7º perfis pelo menu, com "Perfis: N" no rodapé e sem caixa) e `car-switch` (com o `SdkSimulator` em `-sim`: o carro dele ativa o perfil e o seletor acompanha; trocar à mão pelo menu não é desfeito; na janelinha "Editar perfil…", "Carros: …", "+ Carro atual" num perfil sem o carro, e "Limpar"; a janelinha fecha pelo UI Automation). **Como o menu abre:** na rodada de 2026-11-18 (no `3f8bd03`) o menu não abria pelo Toggle do UI Automation: o `Popup` com `StaysOpen=False` pega o mouse ao abrir e fecha na hora com a janela do app em segundo plano, e o `SetFocus` do UI Automation é recusado pelo Windows. Agora o roteiro ativa a janela do app por conta própria antes do Toggle (`[Q65Win]::Activate`, com `AttachThreadInput` ligado à janela da frente: **sem mouse nem teclado**), espera o menu nas janelas do processo e tenta até 3 vezes. **Só se as três falharem, o roteiro clica no centro do seletor** (o ponto é conferido como do app e o cursor volta para onde estava); o passo "o seletor abre o menu" diz por qual caminho abriu ("UI Automation (tentativa N)" ou "clique no seletor"). Durante os casos de perfis, a janela do app vem para a frente. Se o menu não abrir, o caso para com "o menu do seletor de perfil não abriu (<motivo de cada tentativa>)". Na rodada no `a0d2f12` a janela estava na frente e o clique foi dado, e mesmo assim o menu não foi achado; desde então: (1) o menu é procurado nos filhos do desktop do processo, em cada janela visível do processo pelo HWND (`AutomationElement.FromHandle`) e na árvore da janela principal, e o passo diz onde achou; (2) com o seletor marcado (o `IsChecked` liga com o menu aberto) o roteiro não desmarca nem clica, porque isso fecharia o menu, e o clique só vem com o seletor desmarcado; (3) cada tentativa que falha grava um diagnóstico em `<caso>-menu.log` (em `-S`): o estado do seletor, a janela da frente, as janelas de primeiro nível do processo (hwnd, classe, título, visível, retângulo) e o que cada uma tem por dentro, os filhos do desktop do processo, e **uma foto da tela inteira do monitor do app** (`<caso>-menu-<tentativa>.png`: a foto pega o monitor inteiro e pode trazer outras janelas abertas nele; fica só na pasta local `-S`, não vai para lugar nenhum). Na rodada 3 (no `6e9a8c7`) o menu foi achado **pelo HWND**: nem o `Popup` nem a janelinha "Editar perfil…" (janela com dono) aparecem como filhos do desktop no UI Automation, e os dois são procurados primeiro pelo HWND. O menu se reconhece pelo rodapé "Perfis: N" (antes do GR-020, "N de 5 perfis"), porque com o campo do Renomear aberto as ações somem, "Novo perfil" inclusive. O texto do Renomear entra pelo `ValuePattern` e é conferido lendo de volta; **se não pegar, o roteiro usa o teclado** (a janela do app na frente, o foco no campo e Ctrl+A + o texto, por `SendKeys`), e o passo diz o caminho ("texto por ValuePattern" ou "teclado (SendKeys)"). Na saída do console, o "…" de "Editar perfil…" aparece como "." quando a página de código do console não tem o caractere; o roteiro procura o texto certo, lido do `.resx` em UTF-8. Desde a rodada 4 (no `835047e`, quando o menu fechou entre o pedido e o "Confirmar exclusão" e o caso parou com o motivo vazio): o menu já aberto conta como aberto; cada ação procura o botão no menu que acabou de achar e, se ele fechou, abre de novo; se a confirmação da exclusão sumiu, é um passo que falha ("o menu continuou aberto entre Excluir e Confirmar exclusão"), com o diagnóstico, e só depois o roteiro pede de novo, para ainda testar a exclusão; o clique de reserva só sai com o elemento no ponto sendo o seletor (`AutomationElement.FromPoint`) e o teclado só com a janela da frente sendo do app; e todo caminho que falha grava o diagnóstico e para com um motivo. As fotos com o menu aberto (`um-perfil`, `nome-repetido`, `confirmar-exclusao`, `sete-perfis`) pegam a área da tela que cobre a janela principal e o menu (a união dos dois); com o menu fechado na hora da foto, o roteiro diz e tira só a da janela. **Atualização:** `update-offline` (porta 1), `update-current` e `update-new` (servidor de releases do próprio roteiro, um `TcpListener` em 127.0.0.1 numa porta livre, no formato da API do GitHub: "em dia" e "versão 99.0.0 disponível", com a beta de fora no Estável) e `update-beta` (canal Beta); em cada um, a linha do log "Atualizações: Failed (-)", "UpToDate (-)" ou "Available (<versão>)". Assinatura do instalador (L.30): `update-signed` (o servidor do roteiro serve a 99.0.0 com um instalador falso de bytes aleatórios, o `.sha256` e o `.sig` de uma chave de teste gerada na hora, cuja pública vai ao app por `PITWALL_UPDATE_KEY`; "Baixar e instalar" dá "versão 99.0.0 pronta para instalar", com o instalador e o `.sig` na pasta de atualizações), `update-unsigned` (a release sem o `.sig`: "a versão 99.0.0 foi recusada", o botão "Abrir a página de download", nenhum GET do instalador e o log "recusado: Unsigned") e `update-badsig` (o `.sig` de outra chave de teste: o instalador é baixado e apagado, "foi recusada", "recusado: BadSignature", e um novo "Verificar atualizações" não baixa de novo). **Nunca instala:** "Atualizar automaticamente" desligado e conferido antes do "Verificar atualizações" e do "Baixar e instalar"; fora dos casos de assinatura os links do instalador apontam para a porta 1 e o "Baixar e instalar" está na lista negra; nesses três ele só é clicado depois de conferir o ambiente do app, a chave de teste do caso e que todo link da release é do servidor do roteiro; o roteiro não clica em "Instalar agora", "Ver novidades", "Abrir a página de download", Exportar, Alterar pasta, Abrir pasta, Mostrar na pasta nem na área de importar (lista negra). `-Language Portuguese|English|Spanish` e `-Theme Dark|Light` gravam o idioma e o tema no `settings.json` temporário e leem os textos do `.resx` do mesmo idioma (padrão Português e escuro; conferidos nos casos de atualização, 25/11). **Importar é passo manual** (abaixo). `-Case backup-files` não abre o app: grava numa pasta temporária nova (que fica, e diz qual é) uma pasta de dados com 4 perfis e os `.pwhud` de teste do passo manual. **Experimentais, fora do `all` e dos grupos** (só com `-Case <nome>`): `backup-import`, `backup-bad-files` e `backup-old-version`, que importam **arrastando** (um arrasto do Windows que começa com o cursor já na área de importar e solta sozinho, sem clique). **O arrasto OLE por roteiro trava neste PC**: na rodada de 2026-11-15 todo arrasto deu "travou". As travas ficam no código: o cursor real é conferido a cada passo do arrasto, que cancela sozinho, sem soltar nada, em 6 s ou ao mover o mouse; aí o cursor fica com a pessoa e os arrastos seguintes da rodada não são feitos. PASSOU/FALHOU por passo; fotos (nenhuma com uma caixa `#32770` do app aberta), o que o servidor de releases recebeu e as linhas do log do app em `-S` (`<caso>-*`). |
| `special-cases.ps1` | Casos especiais e combustível com o `SdkSimulator` (build Debug, só as opções que o simulador já tem), um app por caso, `-Case` (padrão `all`, 6 casos; `special` ou `fuel` rodam o grupo). **Especiais:** `caution` (`--caution 560-1060` a 10×: a "Média" do Combustível é 2,84 antes, a "Última volta" sob amarela é 1,70 e a média continua 2,84, sem "estimado", depois de duas voltas verdes; fotos do Combustível, do Standings e da Sessão antes, durante e depois), `team` (`--team`, coluna Piloto em "Os dois": "PitWall Racing · … Almeida" no Standings e, depois da troca de piloto da volta 3, "… Teixeira" no Standings e no Relative), `pause` (`--pause 520:25`: "Aguardando o jogo…", os overlays somem, o log "procurando o jogo de novo", conecta de novo, os overlays voltam e a média continua a mesma) e `reconnect` (o simulador termina, o app solta a memória e um simulador novo conecta). **Combustível:** `fuel-low` (12 L a 5×: a faixa "ENTRE NO BOX NESTA VOLTA"), `fuel-planner` (sem licença, tudo grátis desde o GR-020: uma corrida inteira a 20× salva o consumo, log e `data\fuel-history.json`; um simulador novo em tempo real mostra o PLANEJADOR com "1 corrida" na volta de apresentação, e ele some depois da largada). Lê a tela (UI Automation e Win32) sem mouse nem teclado; a "Média" é achada pelo rótulo e pelo valor logo abaixo dele. Fotos, a saída do simulador e o log do app em `-S` (`especiais-<caso>-*`). Fora do roteiro (o simulador não tem): treino → corrida, a marca de reabastecimento e o Inputs e o Radar escondidos com outro piloto ao volante (passos no jogo, abaixo). |
| `app-screens.ps1` | Telas do app sem o jogo (build Debug), um app por caso, `-Case` (padrão `all`, 5 casos; `pages` roda os três idiomas). `intro` (pasta vazia: os 6 passos da introdução, Português, o nome, o cartão do jogo, o passo 4 com os pacotes e "Em qual tela os overlays nascem?" juntos (L.23), o pacote Mínimo no lugar do Essencial marcado, as preferências sem tocar em "Iniciar com o Windows", o "Pronto" com o resumo e "Tamanho dos overlays: N %" pela altura lógica do monitor principal (a regra de 2026-11-27), e "Ir para o app"; confere o `settings.json`, o perfil com Relative e Radar e a escala, o log "Perfil novo" e que a chave Run do Windows ficou como estava), `pages-pt`, `pages-en` e `pages-es` (as 5 páginas do menu e as telas de configuração de cada overlay, com foto; nenhuma cita "iRacing", fora a Ajuda, com o filtro das perguntas do jogo, e o aviso de marcas do Sobre; nas Configurações, "Tela dos overlays" aberta pelo trilho (Select), com a faixa "Agora" e o rodapé da numeração, e a foto (L.23); em cada tela de configuração, o grupo do "Mostrar em" aberto pelo cabeçalho e a foto das três caixas marcadas, o Aparecer do Radar com as três escolhas e, no Standings, a última caixa que não desmarca, com o perfil gravando "Race" e as três marcadas de novo no fim (L.19); tudo grátis (GR-020.1): nenhuma página nem tela de configuração fala em apoiador ("apoiador", "supporter", "apoyo", "extras de", "Tudo grátis"), a tela Overlays sem selo de extras e o Sobre com "Código-fonte" e "Apoiar no Ko-fi" (não clicados); sem licença e sem servidor (GR-020.2): o menu sem a Ativação e a Ajuda com "Reportar um problema" e "Sugerir um recurso" (não clicados: abrem a issue no GitHub, no navegador), o texto que cita o GitHub e nenhum campo de texto além da busca; log sem `[ERR]` nem `[FTL]`), e `edit-background` (**usa o mouse**, dois cliques: um no overlay Sessão, que fica selecionado sem sair do lugar, e um no fundo do modo edição, num ponto conferido do próprio fundo, longe dos overlays e da faixa: a seleção some, o modo edição continua e os overlays ligados ficam por cima do fundo; sai pelo "Concluir" da faixa). Só aperta uma lista fechada de botões; atualizações na porta 1, conferidas antes de abrir. Fotos e o log do app em `-S` (`telas-<caso>-*`). `-WindowMonitor 1920x1080` (ou o número da tela; L.34): a janela abre nessa tela (o WPF abre na tela do mouse, e o roteiro leva o cursor ao meio dela antes de abrir o app, sem clicar, e o devolve depois) e o passo "janela principal inteira na tela" confere a moldura visível dentro da área útil, com a escala da tela e o tamanho lógico; no `intro`, o mesmo passo para a introdução. Depois dele, o passo "centrada na área útil": o retângulo da janela no centro da área útil da tela, com 2 px de folga (a conta do `WindowSizes.CenteredOrigin`). |
| `dry-check.ps1` | Conferência a seco de roteiros (`-Files a.ps1,b.ps1`; sem `-Files`, todos desta pasta), sem abrir nada: erros do parser, variáveis com o nome de um parâmetro (o PowerShell não diferencia maiúsculas: um `$s` interno é o `-S`), funções repetidas, comandos sem definição, variáveis lidas e nunca atribuídas, o C# dos `Add-Type` compilado num PowerShell novo (por um `.ps1` temporário com `-File`) e o BOM. Termina em `RESULTADO: OK` ou `FALHOU (N)`. |
| `test-loop.ps1` | Teste instável (L.33): roda `dotnet test --no-build` de um projeto (`-Project`, `-Filter` opcional) `-Runs` vezes e conta as falhas por teste. `-Cpus N` define o `DOTNET_PROCESSOR_COUNT` do processo de teste (o pool de threads e o xUnit veem só N núcleos, como no runner do GitHub) e `-Burn N` abre N trabalhos do PowerShell em laço para ocupar a CPU, parados no fim. Não abre o app nem janela; as três variáveis do ambiente de teste, com uma pasta de dados temporária apagada no fim. Compile antes. |
| `smoke-publish.ps1` | O app publicado (`artifacts\publish`) abre, mostra a janela e registra a versão. |
| `update-e2e.ps1` | Ensaio da atualização de ponta a ponta com o instalador de verdade, no Windows Sandbox (L.41): `-Prepare`, `-Pack` e `-Cleanup` no PC (não abrem nada) e `-Inside` dentro do Sandbox. Passo a passo em "Ensaio da atualização no Windows Sandbox", abaixo. |
| `run-all.ps1` | Roda os roteiros que não dependem do jogo, um atrás do outro, com um log por roteiro. Aborta no começo se houver um PitWall HUD aberto (diz o pid e o caminho: pode ser o app de verdade). Entre um roteiro e outro, fecha só o que abriu depois do começo e roda da build deste repositório (`-Root`); o resto fica aberto e aparece na saída. |

## Passos manuais
Sempre com o app no build Debug, numa pasta de dados temporária nova e no mesmo comando:
`PITWALL_DATA_DIR=<pasta temporária>`, `PITWALL_UPDATE_URL=http://127.0.0.1:1/releases`
e `PITWALL_SDK_SUFFIX=-sim`. Arquivos de backup só dentro da pasta temporária: nunca na pasta de dados real nem em
Documentos.
- **Exportar** (no lugar de um caso do `backup-profiles-updates.ps1`: o botão abre a caixa Salvar do Windows, cuja
  automação não funciona neste PC). Em Backup › Exportar: desmarcar tudo e clicar em "Exportar arquivo" mostra "Marque
  pelo menos um item para exportar." sem abrir a caixa; com tudo marcado, "Exportar arquivo" para a pasta temporária
  mostra "Exportado: <arquivo>" e "Mostrar na pasta"; "Exportar só o perfil atual" com "Dados pessoais" desmarcado e
  importar o arquivo de volta (passo abaixo) mostra na prévia só o perfil atual e nenhuma linha "Seu nome nas prévias
  passa a ser". O conteúdo do arquivo já é coberto pelos testes do `PitWall.Settings`
  (`BackupTests.Everything_round_trips`, `Sharing_a_layout_leaves_out_personal_data_and_the_rest`,
  `Overlay_settings_without_layouts_drop_positions`, `General_settings_without_personal_data_have_no_name`).
- **Importar por arrasto ou pelo clique** (no lugar dos casos experimentais `backup-import*`, `backup-bad-files` e
  `backup-old-version` do `backup-profiles-updates.ps1`: o arrasto por roteiro trava neste PC e a caixa Abrir não se
  automatiza). Os arquivos saem de `backup-profiles-updates.ps1 -Case backup-files`, que não abre o app: ele grava numa
  pasta temporária nova uma pasta de dados `data\` (4 perfis: Padrão, Treino, Chuva e Noite) e os
  `.pwhud` em `arquivos\`, e diz no fim qual é a pasta. Abrir o app com `PITWALL_DATA_DIR=<pasta>\data` e, em Backup ›
  Importar, arrastar o arquivo do Explorer para a área "Arraste um arquivo .pwhud ou clique para escolher" ou clicar
  nela e escolher pela caixa Abrir (as duas formas dão a mesma prévia):
  - `layout.pwhud` com **Mesclar**: a prévia diz "Entram os perfis: Padrão (importado), Endurance", "Com nome novo, porque o
    nome já existe: Padrão → Padrão (importado)" (sem limite de perfis desde o GR-020), as
    configurações gerais e "Seu nome nas prévias passa a ser: Piloto Importado"; nada muda antes de "Aplicar"; depois,
    "Importado. O estado anterior ficou em Backups recentes." e uma linha "Antes de importar" na lista.
  - `layout.pwhud` com **Substituir tudo**: saem todos os perfis, entram Padrão e Endurance e o ativo vira Endurance;
    "Restaurar" a linha "Antes de importar" da etapa anterior pergunta "Substituir tudo por este backup?" e traz os
    perfis de volta.
  - **Arquivos ruins** (`danificado.pwhud`, `sem-manifesto.pwhud`, `outro-formato.pwhud` e `versao-nova.pwhud`):
    cada um mostra "<arquivo>" não é um backup do PitWall HUD válido., sem prévia e sem backup novo; o backup ilegível
    que vem em `data\backups` não aparece em Backups recentes.
  - **Versão antiga** (`antigo.pwhud`, da 0.0.9, com o perfil "Antigo" no esquema 1): a prévia diz "versão 0.0.9" e
    "Entram os perfis: Antigo"; depois de aplicar, `data\profiles\Antigo.json` tem o esquema atual
    (`"schemaVersion": 5`, o `Profile.CurrentSchemaVersion`) e a taxa das tabelas em 0.

  No fim, fechar o app e apagar a pasta. A lógica já é coberta pelos testes do `PitWall.Settings` (`BackupTests`):
  `Merge_renames_profiles_that_already_exist`, `Merge_has_no_profile_limit`,
  `Replace_takes_the_place_of_every_profile_and_keeps_the_active_one_from_the_file`,
  `Importing_settings_keeps_what_belongs_to_this_pc`, `Not_a_backup_is_rejected` e `Everything_round_trips`. Um
  `.pwhud` de versão mais nova e a migração de um `.pwhud` antigo não têm teste de unidade: o passo manual cobre.
- **Backup automático › Alterar pasta** (a caixa de escolher pasta): escolher uma pasta dentro da pasta
  temporária mostra o caminho em "Pasta:" e o próximo backup automático vai para lá.
- **Gerar relatório de diagnóstico** (Ajuda; a caixa Salvar do Windows, no lugar de um caso do `app-screens.ps1`):
  salvar o `.zip` dentro da pasta temporária mostra "Relatório salvo: <arquivo>"; abrir o `.zip` e conferir que não tem
  o nome digitado na introdução (`docs/10` › Checklist). O conteúdo já tem teste no
  `PitWall.Settings.Tests` (`DiagnosticReportTests.Has_info_settings_profiles_and_logs` e
  `Leaves_out_other_files_and_personal_data`).
- **Configurações › Tela dos overlays** (L.20; nenhum roteiro fotografa este grupo nem clica no botão): com duas telas
  ou mais, conferir as pílulas ("Na tela do jogo" e uma por tela, com "principal" na Tela 1), a miniatura com a
  disposição real e a tela que vale no acento, e a linha do que vale ("Com o jogo fechado, os overlays nascem na tela
  principal (Tela 1)…"). Escolher outra tela e clicar em "Trazer todos para esta tela": os overlays mudam de tela com o
  desenho mantido, a mensagem "Overlays na Tela N…" aparece, e Backup › Backups recentes ganha "Antes de trazer os
  overlays para a Tela N". As contas e o serviço já são cobertos pelos testes (`OverlayScreenTests`,
  `OverlayScreenServiceTests`); a pergunta da tela do jogo tem roteiro (`game-screen.ps1`).
- **No jogo ou numa gravação `.pwrec`** (o `SdkSimulator` não tem a opção; corrida de conferência ou `--replay`, com a
  pasta temporária): treino → corrida no Combustível (o modo treino com "stint de teste" e a caixa de pit voltando na
  corrida), a marca de reabastecimento (a volta com reabastecimento fora da média) e, numa corrida de equipe, o Inputs e
  o Radar escondidos enquanto outro piloto está ao volante.

## Roteiros perdidos (refeitos)
Os roteiros de 2026-10-10 para ~~ativação (servidor falso)~~, ~~atualização~~, ~~backup~~, ~~perfis~~,
~~apoiador~~, ~~casos especiais (equipe, amarela, jogo travado)~~, ~~combustível~~, ~~feedback~~, ~~clique no fundo do
modo edição~~, ~~introdução~~, ~~telas~~, ~~Ajuda~~ e ~~mapa~~ viviam fora do repositório e foram apagados pelo Windows.
Esta pasta existe para isso não acontecer de novo. Refeitos: ativação e apoiador em `activation.ps1` (2026-11-15, L.6
parte 1; saiu com a licença no GR-020.2); atualização, backup e perfis em `backup-profiles-updates.ps1` (2026-11-15,
L.6 parte 2; exportar e importar como passos manuais, acima); o mapa em `map-shot.ps1`; casos especiais e combustível
em `special-cases.ps1`, e introdução, telas, Ajuda, feedback (sem servidor e com o servidor falso; os casos de
feedback saíram no GR-020.2) e o clique no fundo do modo edição em `app-screens.ps1` (2026-11-15, L.6 parte 3; o
relatório de diagnóstico e o que o simulador não tem como passos manuais, acima).
