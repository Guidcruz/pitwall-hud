# Roteiro de backup, perfis e atualização refeito em `tools/qa` (L.6, parte 2 de 3) (2026-11-15)

Branch `etapa/qa-backup-perfis`, criada da `main` (a parte 1, `etapa/qa-ativacao`, está no PR #22, sem merge). A L.6
continua aberta pela parte 3: esta é a parte 2 de 3, escrita e conferida sem abrir nada e rodada na tela em
2026-11-15 (os 10 casos do `all` passaram, 124 passos; importação como passo manual, no fim desta nota).

- **O roteiro:** `tools/qa/backup-profiles-updates.ps1`, no estilo do `activation.ps1` da parte 1 (funções copiadas de
  lá: UI Automation, fotos, PASSOU/FALHOU por passo, detecção Win32 das caixas `#32770`, `LicenseTool issue/inspect`).
  Um app por caso, cada caso numa pasta de dados temporária nova, apagada no fim. `-Case` aceita `all`, um grupo
  (`backup`, `profiles`, `updates`) ou um caso:
  - **Backup:** `backup-import` (grátis com 4 perfis: Mesclar, com "Padrão (importado)" e o "Endurance" de fora pelo
    limite de 5; Substituir tudo, com o ativo do arquivo; "Restaurar" o backup de antes da primeira importação, com a
    pergunta e o backup de antes de restaurar), `backup-import-supporter` (Mesclar sem limite), `backup-bad-files`
    (danificado, sem `manifest.json`, de outro formato e de versão mais nova: "não é um backup válido", sem prévia e sem
    backup de segurança; um backup ilegível na pasta não entra na lista), `backup-old-version` (um `.pwhud` da 0.0.9
    com um perfil do esquema 1 entra migrado para o 3), `backup-auto-free` (automático diário ligado no
    `settings.json`, versão gratuita: nada gravado ao abrir nem ao fechar pelo X; abrir a tela não muda o arquivo;
    chave e frequência desabilitadas; o aviso de apoiador) e
    `backup-auto-supporter` (grava ao abrir; desliga e liga a chave; "Ao fechar o app" e grava de novo ao fechar pelo
    X).
  - **Perfis:** `profiles-free` (criar "Perfil 2", renomear para "GT3 Sprint", nome repetido, nome vazio, duplicar,
    trocar pela pílula, excluir com "Confirmar exclusão", o único perfil com o Excluir desabilitado, limite de 5 ao
    criar e ao duplicar, sem caixa), `profiles-supporter` (de 5 para 7, "N perfis · ilimitados"), `car-switch-free` e
    `car-switch-supporter` (com o `SdkSimulator` em `-sim`; o carro do jogador é a Ferrari 296 GT3: na versão gratuita
    o perfil "GT3" não é ativado e o "+ Carro atual" não aparece; para apoiador, o perfil troca sozinho, trocar à mão
    não é desfeito, "+ Carro atual" passa o carro para outro perfil e "Limpar" tira).
  - **Atualização:** `update-offline` (porta 1: "não deu para procurar agora"), `update-current` (a versão do build e
    a 0.0.1: "você está na versão mais recente"), `update-new` (99.0.0 e a beta 99.1.0-beta.1: no Estável, "versão
    99.0.0 disponível", com "Baixar e instalar" e "Ver novidades" à vista e não clicados) e `update-beta` (apoiador no
    canal Beta: "versão 99.1.0-beta.1 disponível").
- **Importar sem a caixa Abrir:** o app aceita arrastar um `.pwhud` na área de importar (`BackupPage.OnDrop`). O
  roteiro faz um arrasto do Windows (OLE, `Control.DoDragDrop` numa thread STA própria) que começa com o cursor já em
  cima da área, mexe o cursor 1 px a cada 50 ms e solta sozinho depois de 0,8 s, sem apertar o botão do mouse. Antes,
  confere que o ponto é da janela do app (`WindowFromPoint`) e da própria área (UI Automation); o cursor volta para
  onde estava. Depois da revisão, o cursor real é conferido a cada `QueryContinueDrag`: fora do ponto (mais de 2 px)
  ou em cima de uma janela de outro processo, o arrasto cancela sem soltar e o passo dá FALHOU ("arrasto cancelado: o
  cursor saiu do ponto"); a tremida para quando o cursor sai do ponto e nunca mexe nele depois do fim. O arrasto
  cancela sozinho em 6 s, ou ao mover o mouse. Depois da segunda revisão, um arrasto cancelado pela pessoa (o cursor
  saiu do ponto, ou Esc) deixa o cursor onde ela o pôs e desliga os arrastos seguintes da rodada
  (`$script:dragStopped`): cada um dá FALHOU com "arrasto não feito: o mouse foi mexido num arrasto anterior", sem
  pegar o mouse de novo. Só arquivos da pasta temporária do caso. Ele move o cursor: o Guilherme não mexe no mouse
  durante os casos de importar.
- **Exportar e a caixa Abrir viraram passos manuais** (`tools/qa/README.md` › Passos manuais, citados no `docs/10`):
  os dois botões de Exportar só gravam pela caixa Salvar do Windows, cuja automação não funciona neste PC (parte 1). O
  conteúdo exportado já tem teste no `PitWall.Settings` (`BackupTests`). "Alterar pasta" do automático também (caixa de
  escolher pasta).
- **Servidor de releases sem pacote novo:** um `TcpListener` em 127.0.0.1, numa porta livre escolhida pelo Windows,
  compilado no próprio roteiro (`Add-Type`). Responde `GET /releases` no formato da API do GitHub (o mesmo que o
  `UpdateClient` lê) e 404 no resto, e guarda a primeira linha e o User-Agent de cada pedido. Escolhido no lugar do
  `HttpListener` porque este pode pedir reserva de URL (administrador) e o `TcpListener` em 127.0.0.1 não. O
  `FakeSupportServer --release` também imita as releases, mas serve um instalador de verdade: não foi usado.
- **Nunca baixa nem instala:** "Atualizar automaticamente" desligado no `settings.json` de todo caso e conferido antes
  do "Verificar atualizações" (ligado, "há versão nova" começa o download sozinho); os links do instalador, do
  `.sha256` e da página apontam para a porta 1; o `Press` tem uma lista negra (Exportar, Alterar pasta, Abrir pasta,
  Mostrar na pasta, a área de importar, Baixar e instalar, Instalar agora, Ver novidades, Atualizar automaticamente);
  depois do "versão nova", o roteiro confere que a pasta `cache\updates` da pasta temporária ficou vazia e que o app
  só pediu `GET /releases`.
- **Travas:** aborta com o `iRacingSim64DX11`, o `PitWallHUD` ou o `SdkSimulator` abertos, no começo e antes de cada
  caso; recusa a pasta de dados real (pelas Documentos do Windows e pelos caminhos do OneDrive) no `-Root`, no `-S`, no
  `-KeyFile`, num `PITWALL_DATA_DIR` do terminal e em todo arquivo arrastado; só o build Debug; `PITWALL_SDK_SUFFIX=-sim`
  no app e no simulador; `PITWALL_API_URL=http://127.0.0.1:1/` (aborta com outro valor no terminal); `PITWALL_UPDATE_URL`
  só a porta 1 ou o servidor do roteiro, conferido no ambiente do processo do app antes de abrir e antes do Verificar,
  com o servidor vivo e respondendo a marca dele; a porta 1 tem de estar fechada. A chave de desenvolvimento só tem o
  caminho passado ao `LicenseTool`, e só nos casos de apoiador.
- **Nomes:** nenhuma variável interna com o nome de um parâmetro (`-Root`, `-S`, `-Case`, `-KeyFile`); o único uso fora
  do `param()` que atribui é o `$Root` vazio, como na parte 1.
- **Achado, sem mudar o app (corrigido na revisão):** a primeira versão desta nota dizia que abrir a tela Backup na
  versão gratuita grava `backup.auto = false`. Não grava: o `RefreshAuto` faz `AutoOn = Auto && IsSupporter`, o
  `AutoOn` já nasce falso na versão gratuita, e o setter do CommunityToolkit não chama o `OnAutoOnChanged` sem mudança.
  O caso real é outro: quem era apoiador, com a tela já carregada com a chave ligada, e desativa na mesma sessão. No
  próximo `Refresh` da tela, o `AutoOn` passa de verdadeiro para falso e o `OnAutoOnChanged` grava
  `backup.auto = false`, e a escolha se perde. Esse caso não está no roteiro. O `backup-auto-free` agora confere que o
  `settings.json` continua com o automático ligado depois de abrir a tela e testa o "ao fechar": diário e sem backup
  anterior, o automático estaria vencido, e só o bloqueio de apoiador impede o backup.
- **Conferido sem abrir nada:** `ParseFile` sem erros; um verificador do AST (no scratchpad) não achou colisão de nome
  nem comando sem definição; o C# do roteiro compila no PowerShell 5.1 (`Q65Win`, `Q65Drop`, `Q65Releases`); as
  funções puras do roteiro geraram os `.pwhud`, o `settings.json`, o perfil com carro e as releases numa pasta do
  scratchpad, e um console descartável leu tudo com o código do app (`BackupArchive.Read`, `ImportPlanner.Plan`,
  `UpdateClient.Pick`): o `layout.pwhud` entra com "Padrão (importado)" e deixa o "Endurance" de fora no limite
  (inteiro para apoiador), o Substituir tira os 5 e põe os 2 com o ativo "Endurance", o antigo migra para o esquema
  3, os quatro inválidos são recusados com a mensagem esperada, e as releases dão 99.0.0 no Estável, a beta no Beta e
  "em dia" com a versão atual. `ensure-bom.ps1` (UTF-8 com BOM); `dotnet build` sem avisos; `dotnet test` verde.
- **Também:** o `run-all.ps1` ganhou o `backup-profiles-updates`; no `tools/qa/README.md`, a linha na tabela, a seção
  "Passos manuais" e atualização, backup e perfis riscados em "Roteiros perdidos"; o `docs/10` cita o roteiro no
  checklist (perfis, backup e um item novo de atualizações) e no parágrafo dos roteiros. A parte 1 mexia nas mesmas
  partes do README, do `docs/10`, do `run-all.ps1` e da L.6 no roadmap: depois que ela entrou na `main` (PR #22), a
  `main` veio para esta branch e os conflitos ficaram com os dois lados (as duas linhas da tabela, uma seção só de
  "Passos manuais", os roteiros riscados das duas partes, as duas entradas do `run-all.ps1` e as duas partes na L.6).
  No mesmo merge, o `UiaDialog` e o `CloseDialog` copiados foram alinhados com a versão final do `activation.ps1`, com
  a função `Hwnd`.
- **Segunda revisão:** o `UiaDialog` dos dois roteiros devolve nada com o app já fechado (nos casos que fecham pelo X,
  a busca na janela que já não existe podia dar um FALHOU falso); o `Shot` do `activation.ps1` também confere a caixa
  antes de cada parte da foto; no `backup-auto-free`, a checagem do `backup.auto` depois de abrir a tela espera 1 s e
  confere uma vez, em vez de um `WaitFor` que passava na primeira volta.
- **Rodada na tela (Orquestrador, com o "pode rodar", no `fb62bba`): 147/177.** Passaram inteiros o backup automático
  (grátis e apoiador), os perfis (grátis e apoiador) e a troca por carro (grátis e apoiador). Os 30 FALHOU vieram de
  duas causas:
  - **Importar:** nos 4 casos (`backup-import`, `backup-import-supporter`, `backup-bad-files`, `backup-old-version`),
    todo arrasto deu "arrasto: travou" (o `DoDragDrop` não voltou em 11 s), e a prévia não foi conferida. Decisão do
    Guilherme: importar vira passo manual, como exportar. Os 4 casos saíram do `all` e do grupo `backup` e ficaram
    experimentais, só com `-Case <nome>` (como o `file-pick` do `activation.ps1`), com o motivo no cabeçalho: o arrasto
    OLE por roteiro trava neste PC. As travas do arrasto ficam no código. O `all` agora tem 10 casos.
  - **Atualização:** nos 4 casos `update-*`, só o passo "log: Atualizações: …" falhou; os outros passos passaram. O
    `UpdateService` escreve `"Atualizações: {Result} ({Version})"`, com `{Message:lj}` (sem aspas) e o Version "-" sem
    versão nova: "Atualizações: Failed (-)", "UpToDate (-)", "Available (99.0.0)". O padrão antigo era só o começo
    dessa linha, e os bytes do texto são os mesmos no roteiro e no código (NFC), então a causa não ficou clara sem
    rodar. O passo (`UpdateLogStep`) agora casa com a linha inteira (`Atualiza\S*: <resultado> (<versão>)`, sem o
    acento), espera até 5 s e, se falhar, traz no detalhe as linhas de atualização que o log tem, para a próxima rodada
    mostrar o que de fato veio.
- **Passo manual de importar** (`tools/qa/README.md` › Passos manuais e `docs/10`): por arrasto ou pelo clique, com
  Mesclar, Substituir tudo e Restaurar, o limite de 5, os arquivos ruins e a versão antiga. Os arquivos saem do novo
  `-Case backup-files`, que não abre o app: grava numa pasta temporária nova (que fica, para o passo; apagar no fim)
  uma pasta de dados com 4 perfis, versão gratuita, e os `.pwhud` de teste. A lógica tem os `BackupTests`
  (`Merge_renames_profiles_that_already_exist`, `Merge_respects_the_free_profile_limit`,
  `Replace_takes_the_place_of_every_profile_and_keeps_the_active_one_from_the_file`,
  `Importing_settings_keeps_what_belongs_to_this_pc`, `Not_a_backup_is_rejected`, `Everything_round_trips`). Um
  `.pwhud` de versão mais nova e a migração de um antigo não têm teste de unidade; proposta: um teste para cada no
  `BackupTests`.
- **Main trazida de novo** (`9c874df`, com a L.13 e a L.14): o merge entrou sem conflitos.
- **Segunda rodada na tela (Orquestrador, `all` no `5f3d9bc`, 10 casos): 120/124.** Os 4 FALHOU foram o passo do log
  da atualização, e o detalhe novo mostrou a causa: o Serilog escreve o resultado **entre aspas**,
  `[INF] Atualizações: "Failed" (-)`, `"UpToDate" (-)`, `"Available" (99.0.0)` e `"Available" (99.1.0-beta.1)`. O
  `{Result}` é um enum, e o template do `UpdateService` não usa `:l` nele; o `{Message:lj}` do arquivo só tira as aspas
  dos textos, como a versão. A explicação de antes (sem aspas) estava errada. O `UpdateLogStep` agora aceita o
  resultado com ou sem aspas (`Atualiza\S*: "?<resultado>"? \(<versão>\)`), conferido a seco contra as 4 linhas reais
  (casam), contra as mesmas sem aspas (casam) e contra resultado ou versão trocados (não casam). Falta a próxima rodada
  confirmar na tela.
- **Rodada final (Orquestrador):** `-Case updates` no `139ac42` deu "RESULTADO: OK · 33 passos", com os 4 passos do
  log passando. Os outros 6 casos do `all` já tinham passado inteiros no `5f3d9bc` (91 passos). Somando, os 10 casos
  do `all` passaram na tela (124 passos). A parte 2 da L.6 está rodada; importar e exportar ficam como passos manuais
  (`tools/qa/README.md` › Passos manuais). A L.6 continua aberta pela parte 3.
