# 10 · Testes e checklist de qualidade

## Testes unitários (obrigatórios, PitWall.Core.Tests)
Casos mínimos (valores de `docs/05-calculos.md`):

| Caso | Entrada | Esperado |
|---|---|---|
| Combustível · na corrida | total 90, lap 41, lapPct 0,4, fuel 61,4, avg 2,84, margem 1, cap 100 | lapsTank 21,6 · lapsLeft 49,6 · add 82,3 · stops 1 · janela 56–61 |
| Combustível · baixo | lap 59, fuel 5,2 | winEnd 59 → alerta "box nesta volta" · add 87,4 |
| Sem parada | total 30, lap 12, fuel 60,2 | noStop · sobra 7,4 L · 2,6 voltas |
| No limite | total 30, lap 12, fuel 51,0 | needSave · meta 2,74 L/v (−0,10) · splash 4,7 L |
| Parada obrigatória | sem parada + opção ligada | "Parada obrigatória · sem abastecer" · janela 13–29 |
| Poupar evita parada | no limite, X 0,15 | compensa · ganho ~22 s |
| Poupar não compensa | na corrida, X 0,15 | 3,0 L a menos · −0,75 s no pit · custo ~6 s |
| Perda no pit | add 82,3, pitLane 18, vazão 4, pneus 8 | sequencial ~47 s · simultâneo ~39 s |
| Posição após o pit | gap 12,46, rivais [0; 1,902; 5,33; 8,019; 11,204; 13,381; 19,77; 55,115], P6 | ~47 s → P9 (−3); ~39 s → P8 (−2) |
| Planejador | 90 voltas, 2,81 L/v, margem 1, cap 100 | 2 paradas · largar com 85,2 L |
| Esticar stint | fuel 61,4, avg 2,84 | 2,67 L/v (−0,17) |
| Aviso e barra | fuel 5,2 (lap 59) e 61,4, avg 2,84, aviso em 3 voltas, tanque 100 | 1,8 volta → baixo; 21,6 → normal; barra 0,614 |
| Parada que não cabe | lap 1, lapPct 0, fuel 50; parar na volta 17 | tanque 1,72 L · faltam 208,44 · entram 98,28 L |
| iRating | grid fictício de 10 com iR conhecidos | soma dos ΔiR ≈ 0; vencedor positivo; último negativo |
| SOF | iR iguais a 2000 | SOF = 2000 |
| Relative | carros em LapDistPct 0,98 e 0,02 com você em 0,01 | 0,02 à frente; 0,98 atrás (wrap) |
| Voltas atrás | líder 50 voltas + 0,1; carro A 49 + 0,2; carro B 48 + 0,05 | A está 0,9 volta atrás → mostra gap em segundos; B está 2,05 → "+2L" |

## Regras não negociáveis cobertas por teste
Os números são os do `CLAUDE.md`. Os testes de repositório leem `src/` do disco: um projeto novo entra sozinho.
- **Regra 1:** `RepositoryRulesTests.Project_graph_and_dotnet_versions_are_the_agreed_ones` (Core, Settings,
  Online e Recording em `net10.0`, sem `-windows`, e a lista exata de `ProjectReference` de cada projeto) e
  `Shared_build_files_do_not_change_the_dotnet_version`; as contas, nos testes do `PitWall.Core.Tests` (as do overlay
  do Combustível desde a L.32, `FuelOverlayMathTests`).
- **Regra 2:** `RepositoryRulesTests.Only_the_app_knows_the_iRacing_connector` (todo projeto fora o App e o próprio
  conector, inclusive pelas referências de tabela) e `LocalizationTests.Game_name_only_in_help_and_credits`.
- **Regra 3:** `RepositoryRulesTests.Network_calls_only_in_PitWall_Online` e `No_support_server_left_in_the_app` (desde
  o GR-020.2 a única conexão é a das releases no GitHub; o app não envia nada). Os endereços que vêm do servidor só
  valem por HTTPS, ou HTTP no próprio PC (`SecureUrl`: os anexos da release), conferido no `PitWall.Online.Tests`, sem rede.
- **Regra 4:** o mesmo teste do grafo: um overlay que passasse a referenciar o `PitWall.Online` quebra o teste, e
  `EverythingFreeTests` confere que nada fica travado (GR-020.1).
- **Regra 5:** `LocalizationTests.Xaml_has_no_fixed_texts` (atributos de texto, `Run Text`,
  `AutomationProperties.Name`, `Setter` dessas propriedades e o texto solto entre tags), mais as chaves iguais nos três
  `.resx`, os placeholders, nenhum texto vazio e, desde a L.32, `Literal_keys_in_code_exist_in_the_resx` (toda chave
  escrita inteira no C# ou no `{ui:Tr}` do XAML existe no `.resx`; as montadas em tempo de execução têm os testes de
  cada tela).
- **Regra 6:** parte da alocação por quadro tem teto em teste, não o quadro inteiro: o lado da telemetria tem, o
  redesenho dos overlays só em alguns trechos (decisão 31 da auditoria de 2026-11-27). Com teto: `SnapshotAllocationTests`
  (`PitWall.Connectors.IRacing.Tests`: o quadro do conector com 32 carros, até 8 KB, e os acompanhamentos do
  `SnapshotTrackers`, até 1.250 bytes, L.29), o `SessionInfoCacheTests` no reenvio igual do YAML (até 1 KB por
  reenvio), os dois com o `AllocationProbe.EnsureExactCounter` antes de ler o contador, e os testes de "não aloca"
  medidos pelo `AllocationProbe` (no Core: `RelativeCalculatorTests`, `RaceTrackerTests`, `LapDeltaTrackerTests`,
  `PlayerLapTrackerTests`, `DeltaNumberTests` e outros; nos overlays: `InputsRpmBarTests`, `RadarOverlayTests`,
  `MapNumberCacheTests`, trechos do redesenho). O redesenho do Standings, do Relative e do Inputs não tem teto em
  teste (`docs/roadmap.md` › Depois da 0.1.0); ele, a CPU e a memória são medidos na tela (`tools/qa/perf.ps1`, a
  corrida de conferência; `docs/01` §Desempenho).
- **Regra 7:** `ThirdPartyNoticesTests.Has_no_license_that_conflicts_with_the_GPL3` (o aviso de terceiros não cita
  AGPL, GPL 1 ou 2 sem "ou posterior" nem licença comercial ou proprietária; passam a GPL-3.0, a GPL 2 "ou
  posterior", a dupla com a 3 e os textos completos da LGPL-2.1, da LGPL-3.0 e da MPL-2.0; o título da GPL-2.0 só com
  um pacote GPL-2.0-or-later na tabela; o app é GPL-3.0-or-later, e o `Says_the_app_is_GPL3_or_later` confere o
  parágrafo dele), `Every_component_has_an_allowed_license_with_its_text` (na tabela do aviso, só MIT, Apache-2.0,
  BSD, OFL, LGPL-2.1 e 3.0, GPL-3.0, GPL-2.0-or-later e domínio público, ou uma licença dupla com uma delas, cada uma
  com o texto completo; o da GPL-3.0 pode ser só o `LICENSE`), `Lists_every_package_the_app_references` e, no
  `PitWall.App.Tests`, `AppBuildNoticesTests.Lists_every_package_in_the_app_build` (os pacotes transitivos do
  `PitWallHUD.deps.json`; falha com mensagem se o arquivo faltar).
- **Regra 9:** os testes não dependem das variáveis do ambiente de teste (`PITWALL_DATA_DIR`,
  `PITWALL_UPDATE_URL`, `PITWALL_SDK_SUFFIX`; a do endereço da API, que o app já não lia desde o GR-020.2, saiu da trava e dos roteiros no GR-020.8): `AppPaths.For` e `AppLinks.UpdatesFor` recebem o valor, e o
  `dotnet test` passa com e sem elas. A atualização automática desligada fora da pasta padrão: `AutoUpdatePolicyTests`
  (Settings) e `UpdateServiceAutoTests` (App, com um servidor de mentira: acha a versão e não baixa). A chave de teste
  do instalador (`PITWALL_UPDATE_KEY`, só no Debug) também: `InstallerKeys.For` recebe o valor.
- Regras 8 e 10: processo, fora dos testes automáticos.

## Testes com gravações (tools/ReplayRecorder)
Ter pelo menos: corrida curta classe única · multiclasse com pit stops · corrida por tempo · chuva · corrida sem parada · alguém desconectando e sendo rebocado. Rodar o app sobre as gravações e conferir overlays.

**Onde ficam as gravações (decisão de 2026-11-23, item 8 da auditoria; a pasta, decisão do Guilherme de 2026-11-25):** fora do
repositório, em `C:\Users\guidc\pw-gravacoes\`, ao lado dos worktrees (`C:\Users\guidc\pw-wt\`): fora do OneDrive e
do `%TEMP%`, que o Windows esvazia (decisão 16). Uma subpasta por sessão, com o nome da pasta de teste da corrida
(`pw-corrida-AAAAMMDD-HHMM\`), com o `.pwrec`, os `.sessionN.yaml` ao lado e uma linha no `LEIA.txt` da pasta (data,
pista, carro, sessão, para que serve). O `.gitignore` recusa `*.pwrec` em qualquer lugar do repositório: a gravação
traz os nomes e os IDs dos outros pilotos (o YAML da sessão), e só entra num teste versionado depois de trocar nomes
e IDs, como os YAMLs de Oulton Park (decisão de 2026-11-14).
- **Como a gravação chega lá:** o `race-launch.ps1` liga o "Gravar" e o app grava em `recordings\` da pasta de teste
  (`pw-corrida-…`, em `%TEMP%`). No fim da corrida, antes de apagar a pasta de teste, o Orquestrador pede ao
  Guilherme (ou faz, com o "pode" dele) a cópia de `recordings\` para a subpasta nova de `pw-gravacoes\`; se ele pedir
  para apagar a gravação, ela não é copiada.
- **Quem lê:** os agentes leem as gravações dali (o `map-shot.ps1 -Replay`, um programa de leitura no scratchpad que
  passa o `.pwrec` pelos acompanhamentos, sem janela) e nunca as copiam para o repositório.
- **Hoje:** nenhuma `.pwrec` guardada. As da corrida de conferência de 2026-11-14 (Winton e Oulton Park) ficaram nas
  pastas de teste em `%TEMP%` e não existem mais (as pastas `recordings\` estão vazias); os YAMLs anonimizados dos
  testes e as notas daquele dia (`docs/diario/2026-11-14-*`, `2026-11-15-overlays-*`) guardam o que se tirou delas.
  Até a L.1 gerar as próximas, os cenários do `SdkSimulator` fazem o papel da lista acima: a corrida inventada
  (multiclasse, com paradas) e as opções `--caution` (amarela), `--team` (corrida de equipe), `--pause` (pausa),
  `--drivers N` (grid cheio, por exemplo 32), `--session practice|qualify|warmup` (só o tipo da sessão muda, para as
  regras por sessão das tabelas) e `--yaml-every S` (o YAML reenviado a cada S segundos, como o jogo).

## Checklist manual antes de cada versão
- [ ] Jogo em borderless: todos os overlays aparecem, não roubam clique, não piscam.
- [ ] Modo edição: mover, redimensionar, snap, salvar e reabrir na mesma posição; 2 monitores. Roteiros:
      `tools/qa/edit-mode.ps1` (fundo, arrasto com guia, setas, Ctrl+Z, "Padrão"; `-OnlyGrid` só fotografa as
      posições padrão, sem mexer no mouse) e `tools/qa/inputs-split.ps1` (o Inputs separado em três partes).
- [ ] Tela dos overlays (L.20): com "Na tela do jogo", os overlays nascem na tela da janela do jogo, com o jogo de
      mentira: `tools/qa/game-screen.ps1 -GameMonitor 5120x1440 -Answer` (`fake-game.ps1`).
- [ ] Escala do Windows acima de 100 % (decisão 7 da auditoria de 2026-11-23, L.34): um monitor a 125 % e a 150 %, o
      redesenho das telas e o modo edição, no olho do Guilherme (neste PC as três telas estão a 100 %). Roteiro:
      `tools/qa/dpi-scale.ps1 -ExpectScale 125` e `-ExpectScale 150`, com a 1920×1080 da direita na escala e as
      outras a 100 % (perfil novo, grade dos pacotes, modo edição com arrasto entre as telas, "Trazer", as telas do app
      e a introdução); à mão, a janela principal levada da 2K para a tela escalada refaz o tamanho ao soltar, e não no
      meio do arrasto (decisão do Guilherme de 2026-11-27). A escala da 1920×1080 vai e volta pelo
      `tools/qa/set-scale.ps1`. **Passou para a 0.1.0 em 2026-11-27, no `e756092` (L.34):**
      - o roteiro, 606 de 606 a 125 % e 606 de 606 a 150 % (perfil novo a 70 % e a 60 %, os pacotes sem sobreposição,
        o encaixe colado, a divisa, o `-Cross`, o "Trazer", as telas do app e a introdução);
      - a faixa do modo edição em três linhas, conferida nas fotos;
      - o passo à mão a 150 %, pelo Guilherme: "tudo certo, ajustou ao soltar e o painel coube".
      - **A conferir (L.40):** a 1920×1080 a 150 % à **esquerda** da 2K, o arrasto do modo edição pela divisa sem
        piscar: `tools/qa/edit-mode.ps1 -Monitor 1920x1080 -Cross`, que mede a escala e o tamanho da janela a cada
        milissegundo do arrasto (a escala troca uma vez por sentido, o tamanho só ao soltar).
- [ ] Regras: some na garagem e no replay; volta no carro. "Mostrar em" (L.19): com só Quali e Corrida marcadas, o
      overlay some no treino e no warmup e volta na quali; o Radar segue o "Aparecer" só nas sessões marcadas.
- [ ] Trocar perfil (manual e por carro) muda layout e configurações. Criar, renomear, duplicar, excluir, sem limite
      de perfis e a troca por carro, para todos: roteiro `tools/qa/backup-profiles-updates.ps1 -Case
      profiles` (com o `SdkSimulator`; o layout na tela continua no olho).
- [ ] Idioma: pt/en/es em todas as telas; vírgula decimal em pt/es. As 6 páginas do menu e as telas de configuração
      de cada overlay abrem nos três idiomas, com foto: roteiro `tools/qa/app-screens.ps1 -Case pages` (os textos
      continuam no olho, pelas fotos).
- [ ] Introdução na primeira abertura (pasta vazia): os 6 passos, o pacote escolhido no perfil e o "Pronto" com a
      escala pela altura da tela: roteiro `tools/qa/app-screens.ps1 -Case intro`.
- [ ] Sem rolagem (redesenho de 2026-11-18): a tela Overlays a 1440×810 e o passo 4 da introdução a 1100×720 cabem sem
      barra de rolagem, em pt, en e es (os textos em en e es são os mais longos). Numa tela em que a introdução encolhe
      (a 1080p a 150 %: 1026×672, L.34), o passo 4 pode rolar: medido sem janela, cabe em pt e en e rola 19 px em es,
      sem nada cortado (`docs/03` §7); a foto do teste da L.34 confirma. Os 19 px do espanhol nessa tela são aceitos,
      como exceção (decisão do Guilherme de 2026-11-27, `docs/decisoes.md`): não reprovam esta caixa. A tela Overlays é medida sem janela
      desde a L.21 (`OverlaysPageLayoutTests`: o XAML, o tema e as fontes do app, a 1440×810 menos a moldura do Windows
      11 a 100 %, com o "Mostrar em" e as faixas sem corte); na tela, a foto confirma. O passo 4 e as Configurações
      (trilho sem rolar, resumos numa linha, a Tela dos overlays sem rolar) são medidos sem janela desde a L.23
      (`SettingsLayoutTests`, com a mesma medida, `LayoutProbe`).
- [ ] Modo edição: clicar no fundo tira a seleção e mantém o modo edição, com os overlays por cima do fundo: roteiro
      `tools/qa/app-screens.ps1 -Case edit-background` (usa o mouse).
- [ ] Casos especiais com o simulador (`docs/11`): amarela fora da média do Combustível, corrida de equipe com troca
      de piloto, jogo travado e jogo fechado e aberto de novo: roteiro `tools/qa/special-cases.ps1 -Case special`.
      Combustível baixo e o planejador (consumo salvo na bandeirada, planejador na volta de apresentação, para todos):
      `tools/qa/special-cases.ps1 -Case fuel`. Treino → corrida, reabastecimento e o Inputs e
      o Radar com outro piloto ao volante ficam no jogo ou numa gravação (`tools/qa/README.md` › Passos manuais).
- [ ] Cor de destaque e tema claro/escuro aplicados em todas as telas.
- [ ] Opacidade geral e exceção por overlay.
- [ ] Nada fica travado (GR-020.1): perfis sem limite, troca por carro, backup automático, as 5 cores, estratégia e planejador do
      Combustível e o canal Beta em todos os perfis, sem selo nem "N extras" (`EverythingFreeTests`; na tela,
      `tools/qa/app-screens.ps1 -Case pages`). O que ainda não existe fica fora da tela (`docs/00`).
- [ ] Backup: exportar → importar (mesclar e substituir) → restaurar automático. O backup automático (ligado, e o
      desligado de fábrica): roteiro `tools/qa/backup-profiles-updates.ps1 -Case backup`. Exportar e importar
      são passos manuais (`tools/qa/README.md` › Passos manuais): o arrasto por roteiro trava neste PC e as caixas
      Abrir e Salvar não se automatizam.
- [ ] Importar por arrasto ou pelo clique (passo manual): com a pasta e os `.pwhud` de
      `tools/qa/backup-profiles-updates.ps1 -Case backup-files` (não abre o app; 4 perfis), Mesclar
      (o "(importado)" na prévia), Substituir tudo e "Restaurar" o backup de antes, um arquivo ruim
      ("não é um backup do PitWall HUD válido", sem mudar nada) e a versão antiga (o perfil entra migrado para o
      esquema atual, `Profile.CurrentSchemaVersion`, hoje 5). A lógica é coberta pelos `BackupTests` do
      `PitWall.Settings` (`Merge_renames_profiles_that_already_exist`,
      `Replace_takes_the_place_of_every_profile_and_keeps_the_active_one_from_the_file`,
      `Importing_settings_keeps_what_belongs_to_this_pc`, `Not_a_backup_is_rejected`, `Everything_round_trips`) e, desde
      a L.29, pelos `StoreRobustnessTests.Backup_from_a_newer_version_of_the_app_is_rejected` (o `.pwhud` feito por uma
      versão mais nova é recusado) e `Backup_written_by_this_version_leaves_newer_files_out_and_can_be_read_back` (o
      feito por esta versão deixa de fora o arquivo mais novo da pasta e é restaurável), e de ponta a ponta pelo
      `NewerFileBackupTests` (`PitWall.App.Tests`); a migração de um arquivo antigo na tela fica no passo manual.
- [ ] Atualizações: servidor fora do ar, "em dia", versão nova no canal Estável e beta no canal Beta, sem
      baixar nada: roteiro `tools/qa/backup-profiles-updates.ps1 -Case updates` (servidor de releases local do roteiro).
      No mesmo grupo, a assinatura do instalador (L.30), com um instalador falso e chaves de teste geradas na hora:
      `.sig` certo fica "pronta para instalar" (não instala), sem `.sig` e com o `.sig` de outra chave dá "foi
      recusada", nada na pasta de atualizações e o botão "Abrir a página de download" (casos `update-signed`,
      `update-unsigned` e `update-badsig`). Sem janela: `UpdateClientTests` (o `.sig` que falta, ilegível, de outra
      chave, de outra versão e de outro arquivo; a conferência de novo antes de instalar), `InstallerEd25519Tests` (a
      mensagem exata), `InstallerKeysTests` (par separado do da licença, chave de teste só no Debug e o marcador, que
      falha no Release) e `UpdateServiceSignatureTests` (o caminho inteiro até a tela Sobre).
- [ ] Atualização de ponta a ponta com o instalador de verdade (L.41, decisão 27 da auditoria de 27/11): no
      **Windows Sandbox**, com a rede desligada, a 0.0.90 instalada (`/SILENT`), Sobre › "Verificar atualizações" ›
      "Baixar e instalar" › "Instalar agora" até a 0.0.91 reaberta pelo instalador (ProductVersion, DisplayVersion e o
      Sobre na 0.0.91; o log da 0.0.91 na pasta de `PITWALL_DATA_DIR`, que prova que o app reaberto herdou as
      variáveis; os dados com os mesmos hashes; nenhuma DLL velha, nada no cache, nenhum `[ERR]`/`[FTL]`), e os três
      negativos com o instalador real (`.sha256` trocado: ChecksumMismatch; `.sig` de outra chave: BadSignature; sem
      `.sig`: Unsigned), com o app continuando na 0.0.91; opcional, a atualização automática na pasta padrão do
      Sandbox. Os dois instaladores são assinados com uma chave de teste, num worktree descartável em que só a linha
      da pública de produção muda; a main e o Release de verdade não mudam. Roteiro: `tools/qa/update-e2e.ps1`
      (`-Prepare`, os dois `publish.ps1` do Guilherme, `-Pack`, o `ensaio.wsb`, `-Cleanup`; passo a passo no
      `tools/qa/README.md`). Antes da L.7 e a cada mudança no instalador ou na atualização.
- [ ] CPU < 10 % de um núcleo (média) e RAM < 80 MB (média) com os 9 overlays e 32 carros, **sem gravação** (medir 10 min de corrida; 60 carros é o pior caso, só registrado; `docs/01` §Desempenho). A meta vale para o app como o usuário o usa, sem gravação (decisão do Guilherme de 2026-11-28): a gravação é ferramenta de diagnóstico, e o custo dela é medido à parte, sem meta. O comando fixo (decisão 26 da auditoria de 2026-11-27): `powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\perf.ps1 -Profile all -InputsSplit -Drivers 32 -Seconds 600 -YamlEvery 5`, e mais uma rodada igual com `-Drivers 60` (sem meta) e uma com `-Record` (o custo da gravação, sem meta). No jogo, na S1 da corrida de conferência, os primeiros 10 min sem gravação (`race-launch.ps1 -RecordAfter 600`, o padrão; `race-shots.ps1 -Data` separa o trecho). No simulador, em 2026-11-28 (`75a6676`): 7,96 % e 72 MB, PASSOU; 60 carros 8,47 % e 93 MB; com gravação 8,43 % e 84 MB. Falta o jogo. O `perf.ps1` compila antes, diz o commit e a data do binário, conta os overlays visíveis (11 com o Inputs separado) e termina em "RESULTADO: PASSOU" ou "FALHOU" (`tools/qa/README.md` › Medição de desempenho).
- [ ] Nenhuma chamada de rede além das atualizações (as releases do GitHub). O app não envia nada: problemas e ideias abrem a issue no navegador (Ajuda › Reportar um problema, Sugerir um recurso, com os modelos `bug.yml` e `ideia.yml`).
- [ ] Relatório de diagnóstico não contém dados pessoais (passo manual, pela caixa Salvar:
      `tools/qa/README.md` › Passos manuais; o conteúdo tem os `DiagnosticReportTests`, que também conferem que todo
      nome de arquivo dentro do `.zip` é válido no Windows: o perfil sai como `Perfil do _nome_.json`).
- [ ] Textos de interface não citam "iRacing" fora de Ajuda/Créditos/status do jogo (na tela, nos três idiomas:
      `tools/qa/app-screens.ps1 -Case pages`; nos textos, `LocalizationTests.Game_name_only_in_help_and_credits`).
- [ ] Instalador: instala sem administrador, cria o atalho no menu Iniciar e abre o app no fim. Desinstalar pergunta
      se apaga os dados (padrão Não); a desinstalação silenciosa não
      apaga. Para testar a pergunta sem mexer nos dados de verdade, compilar com `/DUserDataDir=<pasta de teste>`.
- [ ] Abertura com dados em situações ruins (`docs/11` §Desconexão e falhas): JSON corrompido vira `.bad` e padrão;
      `settings.json` preso por outro programa espera 3 s e, se continuar, avisa com o motivo e a pasta e fecha; pasta
      de dados inacessível avisa e fecha; nunca fica um processo sem janela. Roteiros: `tools/qa/robustness.ps1` e
      `tools/qa/startup-failure.ps1` (a caixa do aviso e a saída com código 1); sair com a gravação ligada termina o
      processo: `tools/qa/exit-test.ps1`.
- [ ] Gravação e versão mais nova (L.29, `docs/11` §Desconexão e falhas e §Tipos de sessão): perfil preso ao gravar
      mostra a faixa "Não deu para salvar…", sem caixa modal, e ela some na gravação seguinte; `settings.json` ou perfil
      de versão mais nova mostra a faixa com os nomes, e o arquivo continua igual depois de mudar uma opção e fechar;
      a cópia de um arquivo antigo aparece em `backups\antes-da-migracao`. Roteiro: `tools/qa/storage-notices.ps1`.
      A lógica é coberta sem janela pelos `StoreRobustnessTests` (`PitWall.Settings`) e `StorageNoticeTests`
      (`PitWall.App`); a thread de telemetria que volta depois de um erro, pelo
      `IRacingConnectorTests.An_error_outside_a_frame_does_not_stop_the_thread_for_good`.
- [ ] Release: notas de `artifacts\PitWallHUD-<versão>-notas.md` com o que mudou escrito; SHA-256 das notas igual ao do
      `.sha256`; o `.sig` anexado junto (sem ele o app recusa a atualização) e conferido pelo `publish.ps1`
      (`InstallerTool installer-verify`, com a pública do app); se o "Como instalar" do `README.md` mudou, conferir que as âncoras `#como-instalar`,
      `#bloqueado-sem-executar-assim-mesmo` e `#how-to-install` ainda existem (as notas de release apontam para elas). O app publicado abre e registra a versão: `tools/qa/smoke-publish.ps1`.

## Build e testes no GitHub
O workflow "Build e testes" (`.github/workflows/build-test.yml`, L.33) roda num runner `windows-latest` do GitHub
Actions:
- **Quando:** a cada PR para a `main` (aberto, commit novo, reaberto, e a etiqueta `pronto` posta) e à mão
  (`workflow_dispatch`, pelo botão "Run workflow" na aba Actions do GitHub: o `gh workflow run` é negado aos agentes
  pelo `settings.json` e pelo hook). O push na `main` não dispara (decisão de 26/11, pela cota de minutos): o PR já
  testa o resultado do merge com a `main`. Um commit novo no mesmo PR cancela a execução anterior, e a etiqueta
  `pronto` cancela a execução só Debug do mesmo commit. Outra etiqueta qualquer também dispara o evento, mas o job é
  pulado pelo `if` dele, sem gastar minutos, e fica num grupo de `concurrency` só dele, para não cancelar a execução
  de verdade.
- **O que roda:** a cada commit, `dotnet restore`, `dotnet build -warnaserror` e `dotnet test` em Debug. O `dotnet
  build -warnaserror` e o `dotnet test` em **Release** e o `dotnet format --verify-no-changes` na solução inteira só
  rodam com o PR pronto para o merge, com a etiqueta `pronto`, ou à mão (decisões de 26/11, pela cota: os três passos
  são cerca de 3 dos 7 minutos de cada execução). A abertura do PR e os commits do meio (o commit da tela na nota, as
  correções) rodam só Debug; no meio do PR, o format dos arquivos do diff continua conferido pelo `testador` em toda
  etapa. Com a etiqueta posta, um commit novo também roda os três, e por isso ela sai antes de um commit depois dela
  (abaixo). Os testes que mudam com a configuração, como os do `InstallerKeysTests`, rodam
  nas duas no check completo. Com o SDK do PC (10.0.401) e o checkout com CRLF, como aqui (num checkout em LF o
  `dotnet format` acusa espaço em branco). O SDK fica fixado por um `global.json` que o workflow
  grava na pasta-mãe do checkout, fora do repositório, com `rollForward: disable`: a imagem do runner já traz
  outros SDKs, mais novos, e sem ele o `dotnet` usaria o mais alto; o passo "Versões" para o job se vier outro.
  Subiu o SDK do PC, sobe a versão no workflow (no `global.json`, no `setup-dotnet` e na conferência).
- **Como:** só leitura (`permissions: contents: read`), sem segredo, sem `pull_request_target`, o checkout sem
  guardar a credencial e as ações fixadas pelo SHA do commit. As três variáveis do ambiente de teste vão no job
  como segunda trava (`PITWALL_DATA_DIR` numa pasta do runner, a porta 1 nas atualizações, o `-sim`).
- **O que não roda:** nada que abre janela: os roteiros de `tools/qa`, os testes na tela e a corrida de conferência
  continuam com o `testador` e o Guilherme. O runner não tem a chave de desenvolvimento nem o jogo, e nenhum teste
  precisa deles: a licença e o instalador são testados com pares gerados na hora e as chaves públicas do código.
- **O nome do check** diz se o Release e o format rodaram: "Build e testes (completo: Debug, Release e format)" com
  a etiqueta `pronto` ou à mão, "Build e testes (só Debug)" nos outros commits. O `gh pr checks <n>` continua dizendo
  se passou e mostra os dois nomes; no commit em que a etiqueta entrou, o "(só Debug)" pode aparecer cancelado, ao
  lado do "(completo: …)". O job pulado de outra etiqueta aparece com o texto cru da expressão do nome (o GitHub não
  avalia o nome de um job pulado), como `skipped`, e não encobre nem cancela o check completo (conferido no PR #57).
- **A etiqueta `pronto`:** criada uma vez no repositório, pelo Orquestrador (no privado de antes e, desde o GR-020.8,
  no público, que passou a ter o código):
  ```
  gh label create pronto --repo Guidcruz/pitwall-hud --color 0E8A16 --description "Pronto para o merge: o workflow roda também o Release e o format"
  ```
  Entra só no fim (`C:\Projetos\GuiRacingApps\CLAUDE.md` › PitWall HUD › Portões do PitWall), com `gh pr edit <n> --add-label pronto`: quando o Orquestrador
  vai chamar o Guilherme para o merge, depois da tela e do commit dela na nota, com os vereditos do `revisor` e do
  `testador` no último commit. O PR nasce sem ela. Vai logo depois do push desse último commit, sem esperar a
  execução só Debug terminar: a da etiqueta a cancela. Se precisar de um commit depois dela, o Orquestrador a tira
  antes do push (`gh pr edit <n> --remove-label pronto`; o `unlabeled` não dispara o workflow), confere os portões
  que voltarem e a põe de novo quando o PR estiver pronto. Cada mudança de etiqueta é um comando, com a pergunta
  avisada antes.
- **A conferência do check completo no último commit** (no Git Bash). Primeiro o hash do último commit do PR, com o
  número do PR no lugar do `<n>`:
  ```
  gh pr view <n> --json headRefOid --jq .headRefOid
  ```
  Depois, com esse hash colado no lugar do `<hash>`, as execuções dele e os passos da escolhida (o `gh run view` não
  está na lista `allow` do `settings.json` e pergunta; o `gh pr view` e o `gh run list` não):
  ```
  gh run list --workflow build-test.yml --commit <hash> --json databaseId,event,status,conclusion --jq '.[] | "\(.databaseId) \(.event) \(.status) \(.conclusion)"'
  gh run view <id> --json headSha,conclusion,jobs --jq '"commit \(.headSha): \(.conclusion)", (.jobs[] | "job \(.name): \(.conclusion)", (.steps[] | select((.name | endswith("Release")) or .name == "dotnet format") | "  \(.name): \(.conclusion)"))'
  ```
  O `<id>` é o da execução `completed success` da lista (a mais nova vem primeiro; uma `cancelled` no mesmo commit é
  a só Debug que a etiqueta cancelou). Uma execução com o job `skipped` e sem passos é a de outra etiqueta: use a
  anterior. Passou completo quando sai, com o hash do primeiro comando:
  ```
  commit <hash>: success
  job Build e testes (completo: Debug, Release e format): success
    Build Release: success
    Testes Release: success
    dotnet format: success
  ```
  Com `skipped` nos três passos (e o job "(só Debug)"), o Release e o format não rodaram nessa execução: falta a
  etiqueta, ou a execução da etiqueta ainda está na lista como `in_progress` ou `queued` (espere e liste de novo).
- **O portão:** o Orquestrador confere o "(só Debug)" verde a cada commit e, antes de chamar o Guilherme para o
  merge, o check completo verde, com o Release e o format, no último commit do PR (`C:\Projetos\GuiRacingApps\CLAUDE.md` › PitWall HUD › Portões do
  PitWall); vermelho volta ao desenvolvedor. Com a cota do mês acabada (2.000 minutos no plano grátis; o Windows
  conta 2×), o workflow não roda: o PR diz "workflow sem minutos (<mês>/<ano>)" e o portão volta a ser o build e os
  testes do `revisor` e do `testador`, como antes da L.33.

## Servidor de apoio (retirado)
Não há servidor de apoio desde o GR-020.2: o app só busca atualizações no GitHub e não envia nada. Os testes de webhook, escolha, lançamento, feedback e keepalive saíram com o servidor (e, no site, com o GR-020.4). No app, conferir (roteiro `tools/qa/app-screens.ps1 -Case pages`, nos três idiomas) que a Ajuda tem "Reportar um problema" e "Sugerir um recurso" (abrem a issue no navegador, `HelpPageTests`), "Gerar relatório de diagnóstico" e só o campo da busca, sem formulário; e que o Sobre tem "Código-fonte" e "Apoiar no Ko-fi".

## Acessibilidade
- Navegação por teclado no gerenciador (Tab, Enter, Espaço, setas nos grupos de pílulas).
- Nomes acessíveis em botões só com ícone.
- Ganho/perda nunca só por cor (▲/▼ e +/−).

## Roteiros na tela (`tools/qa`)
Scripts PowerShell que abrem o app de verdade (com o `SdkSimulator` quando precisam de telemetria) e conferem desempenho, robustez da abertura, modo edição, saída com gravação, backup, perfis e atualização (`backup-profiles-updates.ps1`), casos especiais e combustível com o simulador (`special-cases.ps1`), introdução, telas nos três idiomas, Ajuda e o clique no fundo do modo edição (`app-screens.ps1`), as faixas de gravação e de versão mais nova (`storage-notices.ps1`), a tela do jogo (`game-screen.ps1`), fotos de um overlay e do Mapa (`overlay-shot.ps1`, `map-shot.ps1`) e o app publicado; `run-all.ps1` roda os que não dependem do jogo, e o `dry-check.ps1` confere os roteiros a seco, sem abrir nada. Todos usam pasta de dados temporária, servidor desligado (na atualização, um servidor de releases local do próprio roteiro, que só serve um instalador falso de bytes aleatórios nos casos de assinatura, nunca instalado), a porta 1 nas atualizações (`PITWALL_UPDATE_URL`) e a memória do simulador, e abortam com o iRacing aberto. Desde a L.37 (decisão 1 da auditoria de 2026-11-27), os que abrem o app compilam o que abrem antes, na configuração pedida (os que ainda só conferem o `.exe` estão listados no `tools/qa/README.md`), e o `QaScriptsTests` confere isso e as três variáveis em todo roteiro que abre o app. A exceção, de propósito, é a corrida de conferência (`race-launch.ps1` e `race-shots.ps1`): roda com o jogo aberto e sem o `-sim`, numa pasta de teste, com as atualizações na porta 1 (`CLAUDE.md`). Eles ficam no repositório desde 2026-10-23 porque os roteiros de 2026-10-10 viviam fora dele e foram apagados pelo Windows; desde a L.6 parte 3 (2026-11-15) todos foram refeitos, e o README da pasta guarda a lista e os passos manuais.
