# 01 · Arquitetura

## Visão de alto nível
```
┌──────────────────────┐   60 Hz    ┌───────────────────┐   eventos/snapshot   ┌────────────────────┐
│ Conector do jogo     │──────────▶│ PitWall.Core       │────────────────────▶│ Overlays (WPF)      │
│ (IRacingConnector)   │  RaceSnapshot  cálculos, histórico │  5–60 Hz por overlay │ janelas transparentes│
└──────────────────────┘           │ (combustível, gaps,│                     └────────────────────┘
                                    │ iR, stint, pit…)   │
                                    └─────────┬─────────┘
                                              │ settings / perfis
                                    ┌─────────▼─────────┐
                                    │ App (gerenciador) │  WPF, MVVM, bandeja, atalhos globais
                                    └───────────────────┘
```

## Solução (.sln)
```
PitWallHUD.sln
├─ src/
│  ├─ PitWall.Core/                 # sem WPF. Modelos, cálculos, acompanhamento da corrida, regras
│  │  ├─ Model/                     # RaceSnapshot, SessionInfo (pilotos, classes), Enums
│  │  ├─ Calc/                      # DeltaNumber, FuelCalculator, FuelHistory, FuelStrategy, GapCalculator,
│  │  │                             # InitialOverlayScale, IRatingEstimator, LapsRemaining, MapProximity, NextTurnsMap,
│  │  │                             # PitMenu, PitStopModel, Precipitation, PreviewFit, Radar, RelativeCalculator,
│  │  │                             # SessionClock, ShiftLight, StandingsBuilder, StandingsFilter, SteeringWheel,
│  │  │                             # TableSessionRules, TractionControl, Wind
│  │  ├─ Tracking/                  # o que se acumula de um quadro para o outro: RaceTracker (status, stint,
│  │  │                             # paradas e idade do pneu de cada carro), LapDeltaTracker, PlayerLapTracker,
│  │  │                             # RaceFuelRecorder, SectorTimesTracker, TrackMapTracker, TrackMapAlign,
│  │  │                             # TrackTempTrendTracker, e o SnapshotTrackers, que os chama a cada quadro (L.29)
│  │  ├─ Telemetry/                 # InputHistory (gráfico do Inputs), RateMeter, TelemetryConnectorBase
│  │  ├─ Formatting/                # CachedText (texto refeito só quando o valor muda), CarBrands, Countries,
│  │  │                             # DeltaNumberText, RaceFormat, TrackNames (pista + configuração), Units
│  │  ├─ Rules/                     # VisibilityRules (garagem, replay, tipo de sessão), HideDelay, ApproachHold
│  │  │                             # (folga e espera do Radar "com carro chegando"), RadarAppearCheck (a sequência
│  │  │                             # do "Quando aparece" do Radar)
│  │  └─ Abstractions/              # ITelemetryConnector, ITelemetrySource, IClock, GameInfo, ScreenRect
│  │                                # Futuro (não existe ainda): tendência de ritmo (2.6, §5.5) e o aprendizado de
│  │                                # pit lane, vazão e pneus (2.7b, §5.6); a parte fixa do modelo de pit é o PitStopModel (2.7a)
│  ├─ PitWall.Connectors.IRacing/   # leitor próprio da memória do SDK (Sdk/) + YAML (Session/) → RaceSnapshot;
│  │                                # GameWindow: a janela do simulador para a "Tela dos overlays" (L.20)
│  ├─ PitWall.Recording/            # gravação .pwrec (MessagePack+LZ4) e ReplayConnector (reproduz como se fosse o jogo)
│  ├─ PitWall.Settings/             # perfis, settings de cada overlay, backup, import/export, migração de versão,
│  │                                # mapas oficiais das pistas, histórico de consumo e mapas gravados (JSON)
│  ├─ PitWall.Online/               # a única conversa com a internet: atualizações (releases do GitHub, SHA-256,
│  │                                # assinatura Ed25519 do instalador) e AppLinks (repositório, issues, Ko-fi, site)
│  ├─ PitWall.UI/                   # WPF compartilhado por App e Overlays: tema (gerado de tokens.json),
│  │                                # fontes, idiomas (Strings.resx + {ui:Tr}), conversores, estilos e
│  │                                # componentes (Controls: grupo recolhível, ui:Ui.Description/Pill)
│  ├─ PitWall.Overlays/             # janelas e views de cada overlay (WPF): Hosting (janela, modo edição, atalhos,
│  │                                # encaixe), Common, Standings, Relative, Fuel, Inputs, Session, Delta, Radar, Map,
│  │                                # Sectors, Preview (a corrida de exemplo), Assets (bandeiras e logos) e
│  │                                # Native: a casa do P/Invoke de janela e monitor
│  └─ PitWall.App/                  # gerenciador (Pages: Overlays, Configurações…), bandeja, atalhos, onboarding, atualização
├─ tests/
│  ├─ PitWall.Core.Tests/           # xUnit — todas as fórmulas de docs/05
│  ├─ PitWall.Connectors.IRacing.Tests/  # memória do SDK falsa em byte[]: leitor, YAML, snapshot, conector
│  ├─ PitWall.Recording.Tests/
│  ├─ PitWall.Settings.Tests/
│  ├─ PitWall.Online.Tests/        # atualizações e assinatura contra um servidor falso
│  ├─ PitWall.Overlays.Tests/      # presenters dos overlays, encaixe, textos (LocalizationTests) e as regras do
│  │                               # repositório (RepositoryRulesTests, ThirdPartyNoticesTests, PowerShellEncodingTests,
│  │                               # QaScriptsTests: os roteiros de tools/qa compilam antes e definem as 4 variáveis)
│  └─ PitWall.App.Tests/           # telas e ViewModels do app (Overlays, configurar, Configurações, Backup,
│                                  # Ajuda, Sobre, introdução), medidas de layout sem janela (LayoutProbe), faixas de
│                                  # gravação, atualização e avisos de build; o EverythingFreeTests trava a tabela do docs/00
└─ tools/
   ├─ qa/                           # roteiros de teste na tela (PowerShell): desempenho, robustez, modo edição, corrida de conferência (README lá)
   ├─ ReplayRecorder/               # grava snapshots em arquivo para testar sem o jogo (record / info)
   ├─ InstallerTool/               # gera o par de chaves do instalador e o assina/confere (installer-keygen/check/sign/verify)
   ├─ SdkSimulator/                 # imita a memória do iRacing com uma corrida inventada (testar sem o jogo);
   │                                # --caution, --team, --pause, --drivers e --session para os casos do docs/11
   ├─ FakeUpdateServer/             # servidor de releases falso (/releases e /dl), em 127.0.0.1 (testar a atualização)
   ├─ track-maps/                   # build_official_maps.py: gera os mapas oficiais das pistas (README lá)
   ├─ migracao/                     # check-split.ps1: conferiu a divisão do docs/08 (uso único)
   └─ gen-theme.py                  # gera src/PitWall.UI/Theme/*.xaml a partir de design/tokens.json
build/publish.ps1                   # release: app autocontido, assinatura, instalador, SHA-256 e .sig (ver "Distribuição")
installer/PitWallHUD.iss            # instalador (Inno Setup 6)
site/                               # texto da página do projeto no site (pt/en/es); Privacidade e Termos moram só no site
LICENSE                             # GNU GPL v3 (o texto oficial); o código é GPL-3.0-or-later; vai junto do app como LICENSE.txt
THIRD-PARTY-NOTICES.txt             # licenças de terceiros e o que fica fora da GPL, vai junto do app
```

### Grafo de projetos
Travado pelo `tests/PitWall.Overlays.Tests/RepositoryRulesTests.cs` (`Project_graph_and_dotnet_versions_are_the_agreed_ones`,
mais `Shared_build_files_do_not_change_the_dotnet_version` e `Only_the_app_knows_the_iRacing_connector`). Cada projeto
de `src/`, a versão do .NET e as referências a outros projetos:

| Projeto | .NET | Referencia |
|---|---|---|
| `PitWall.Core` | `net10.0` | nada |
| `PitWall.Settings` | `net10.0` | Core |
| `PitWall.Online` | `net10.0` | nada |
| `PitWall.Recording` | `net10.0` | Core |
| `PitWall.Connectors.IRacing` | `net10.0-windows` | Core |
| `PitWall.UI` | `net10.0-windows` | Core, Settings |
| `PitWall.Overlays` | `net10.0-windows` | Core, Settings, UI |
| `PitWall.App` | `net10.0-windows` | Connectors.IRacing, Core, Online, Overlays, Recording, Settings, UI |

- Core, Settings, Online e Recording ficam em `net10.0` puro: é isso que os mantém sem WPF (regra 1).
- Os overlays não conhecem a rede (Online): nenhuma trava de recurso entra por uma referência nova (regra 4).
- Só o App conhece o conector do iRacing, direto ou por tabela (regra 2).
- Os projetos de teste e as ferramentas (`tests/`, `tools/`) não entram no teste; o `SdkSimulator` e o `ReplayRecorder` referenciam o conector de propósito (imitam ou gravam o jogo).
- **Uma referência nova, ou um projeto novo em `src/`, é decisão do Guilherme.** Ela muda, juntas, este grafo, o
  `RepositoryRulesTests` e o `docs/decisoes.md`; sem isso o teste falha.
- **Exceção registrada (2026-11-02):** os catálogos do jogo (mapas oficiais das pistas, marcas dos carros) podem ficar
  fora do conector (hoje em `PitWall.Settings/OfficialTrackMaps` e `PitWall.Core/Formatting/CarBrands`). A chave
  (jogo, pista) entra quando chegar o segundo jogo, e o YAML da sessão passa a sair pela interface do conector.
- **Exceção registrada à regra 1 (decisão 13 da auditoria de 2026-11-27):** as contas de posição e de janela moram
  fora do Core: `PlacementMath`, `SnapMath` e `ScreenList.Thumbnails` em `PitWall.Overlays/Hosting`, e `WindowSizes` em
  `PitWall.Settings`. Nenhuma usa WPF (só números e os tipos de monitor do `Overlays/Native`, `MonitorInfo` e
  `PixelRect`), e cada uma tem o seu teste (`PlacementMathTests`, `SnapMathTests`, `OverlayScreenTests` e
  `WindowSizesTests`). Vão para o Core depois da 0.1.0, junto com a unificação do `PixelRect` e do `ScreenRect`
  (`docs/roadmap.md` › Depois da 0.1.0).

Não há servidor de apoio: o app só busca atualizações nas releases do GitHub (GR-020.2). Problemas e ideias viram
issues no GitHub, abertas no navegador (`AppLinks.NewIssue`); o app não envia nada.

## Modelo comum (independente de jogo)
Código em `src/PitWall.Core/Model/`. Resumo:
```csharp
// Uma foto por frame, imutável. Session é a MESMA instância entre frames até o jogo mudar pilotos/sessão.
public sealed record RaceSnapshot(long Sequence, double SessionTime, DateTime CapturedAtUtc,
    SessionInfo Session, SessionState State, WeatherState Weather, PlayerState Player,
    IReadOnlyList<CarState> Cars, int PlayerCarIdx);

// Muda raramente: pista, sessão atual, classes e pilotos (pace car e espectadores já filtrados).
public sealed record SessionInfo(int Version, long SubSessionId, int SessionNum, string SessionName,
    SessionKind Kind, string TrackName, string? TrackConfig, double TrackLengthKm,
    bool IsTimed, int? TotalLaps, double? TotalTimeSec, int? IncidentLimit, bool IsTeamRace,
    IReadOnlyList<CarClass> Classes, IReadOnlyList<Driver> Drivers,
    IReadOnlyList<ResultPosition> QualifyResults, PlayerCarInfo PlayerCar,
    long SeriesId = 0, int? TrackId = null, IReadOnlyList<double>? SectorStarts = null);   // Multiclass => Classes.Count > 1

// O seu carro: tanque, limite de combustível da série, densidade, tempo estimado e as luzes de troca (Inputs).
public sealed record PlayerCarInfo(double FuelCapacityLiters, double MaxFuelPct, double FuelKgPerLiter,
    double? EstLapTimeSec, ShiftLightRpm? ShiftLights = null);

public sealed record Driver(int CarIdx, string Number, string Name, string ShortName, string Initials,
    string? TeamName, string? CountryCode, CarClass Class, string CarName, string? CarNameShort,
    string? CarPath, int? IRating, License? License, long UserId, long TeamId);

// Muda a cada frame; o piloto vem por referência (sem copiar textos).
public sealed record CarState(Driver Driver, int Position, int ClassPosition, int Lap, int LapCompleted,
    double LapDistPct, double? LastLapSec, double? BestLapSec, double? EstTimeSec, double? GapToLeaderSec,
    bool OnPitRoad, TrackSurface Surface, RaceFlags Flags, int? TireCompound, int? FastRepairsUsed);

public sealed record SessionState(int SessionNum, SessionPhase Phase, RaceFlags Flags,
    double? TimeRemainingSec, int? LapsRemaining, double? TimeOfDaySec, bool IsReplay);

public sealed record WeatherState(double? TrackTempC, double? AirTempC, double? WindSpeedMs, double? WindDirRad,
    double? HumidityPct, double? FogPct, double? PrecipitationPct, TrackWetness Wetness, int? Skies);

public sealed record PlayerState(/* combustível (L, %, L/h, tanque, máx. permitido), pedais, volante,
    marcha, velocidade, RPM, ABS, volta e % da volta, tempos, deltas (nulos quando o jogo diz que não valem),
    incidentes, menu de pit (PitServiceRequest), no carro/garagem, carros ao lado, orientação, composto,
    giro máximo do volante, nível de TC */);
```
- O conector preenche o que conseguir; campos indisponíveis ficam `null` e os overlays escondem o que é nulo.
- **Derivados não ficam no snapshot** (SOF, voltas restantes estimadas, paradas, stint, status OFF/REB/DC): são calculados no `PitWall.Core` (Etapa 2) a partir dos snapshots.
- Alocação: um snapshot por frame (imutável, de propósito, para ser lido de qualquer thread). `SessionInfo`, pilotos e textos são reaproveitados; o leitor do SDK copia a telemetria para um buffer fixo.

## Fluxo de dados e threads
- **Thread de telemetria** (cada conector tem a sua, ex.: `IRacingConnector`): espera o evento de dados novos do SDK (60 Hz), monta `RaceSnapshot` (imutável) e publica em `ITelemetryConnector.Latest` (`volatile`) + evento `SnapshotReady`. Sem dados por 2 s → "Aguardando o jogo…". Um quadro ruim é registrado e pulado; um erro fora da leitura do quadro (abrir a memória, esperar o jogo, quem ouve o estado) também não para a thread: ela registra (as 20 primeiras vezes), espera 1 s e procura o jogo de novo (L.29).
- **Core** (mesma thread): atualiza históricos (fim de volta, entrada/saída do pit, consumo por volta, temperatura da pista a cada 30 s) e acompanha cada carro (`RaceTracker`: status OFF/REB/DC, stint, paradas, idade do pneu) e o jogador (`LapDeltaTracker`, `PlayerLapTracker`, `SectorTimesTracker`, `RaceFuelRecorder`, `TrackMapTracker`…), juntos no `SnapshotTrackers` (cada um falha por si) e chamados pelo `TelemetryService` do App a cada snapshot. As contas (combustível, janela, ganho de iR, gaps, projeção após o pit) são funções do `Calc/`, chamadas a partir dos presenters e ViewModels, que só montam os textos (o Combustível desde a L.32, C9); não existe um objeto `DerivedState`. A tendência de ritmo (2.6) é futura.
- **UI**: cada overlay tem um `DispatcherTimer` na sua taxa (tabelas 5/10/20 Hz); o Inputs desenha no `CompositionTarget.Rendering`, limitado a 30 ou 60 Hz (no máximo 30 com o modo de pouca CPU). Cada um lê o último snapshot + derivados e atualiza o ViewModel. Sem fila: sempre o mais recente.
- SessionInfo (YAML do iRacing) só é re-lido quando o contador de atualização muda, e só é lido de novo pelo YamlDotNet quando muda o que o app usa dele (`SessionInfoCache`, §Desempenho). Esse parse roda numa thread do pool, fora da thread de telemetria; o snapshot segue com o último `SessionInfo` pronto até o novo chegar. Só o primeiro YAML depois de abrir a memória do jogo é lido na hora.

## Janelas de overlay
- `Window` com `WindowStyle=None`, `AllowsTransparency=True`, `Background=Transparent`, `Topmost=True`, `ShowInTaskbar=False`.
- Estilos estendidos via `SetWindowLong`: fora do modo edição `WS_EX_LAYERED|WS_EX_TRANSPARENT|WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE` (click-through). No modo edição remove `WS_EX_TRANSPARENT`.
- Posição/tamanho/escala salvos por perfil e por monitor (guardar identificador do monitor + posição relativa).
- Evitar efeitos caros (DropShadowEffect/BlurEffect animados). Sombra estática pré-renderizada ou nenhuma.
- **Requisito do usuário:** jogo em janela sem bordas (borderless). Tela cheia exclusiva não permite overlays por cima — explicar na Ajuda e na introdução.
- VR: fora do escopo inicial (Ajuda explica; layout VR é etapa futura).

## Modo edição
- Atalho global Ctrl+Shift+E (registrado com `RegisterHotKey`).
- Todos os overlays (inclusive desativados, como fantasmas tracejados) ficam visíveis; encaixe nos outros overlays, na tela e numa grade de 8 px (`SnapMath`, guias no fundo); grade de 32 px desenhada; alças nos cantos; etiqueta com posição, tamanho, escala e "Padrão"; setas e Ctrl+Z pelo fundo do modo edição.
- Os overlays mostram a corrida de exemplo (a mesma da prévia das configurações), **mesmo com o jogo aberto**: assim cada um aparece no tamanho que terá numa corrida. No treino, o Combustível ao vivo é menor e foi posicionado em cima do Relative (corrida de conferência de 2026-10-09).
- Arrastar/redimensionar atualiza o perfil atual. Sair do modo edição salva.
- Partes de um overlay (`OverlayDefinition.ParentId`, hoje só o Inputs separado): cada parte é uma janela com posição e escala próprias no perfil (`inputs.trace`, `inputs.pedals`, `inputs.wheel` no dicionário `overlays`), mas liga, desliga, segue o "Mostrar em" e a opacidade do overlay dela. `Present` diz se a janela existe agora (com o Inputs separado, o inteiro some e as partes aparecem). O backup leva as partes junto (`OverlayIds.WithParts`).

## Persistência
```
Documents\PitWallHUD\
  settings.json          # gerais: idioma, tema, cor de destaque, inicialização, unidades, desempenho, notificações
  profiles\<nome>.json   # layout + settings de cada overlay + regras automáticas + atalhos
  data\fuel-history.json # consumo salvo por carro+pista (planejador)
  data\track-maps\<id>.json  # traçado gerado na 1ª volta (encaixado na orientação do mapa oficial, quando há)
  data\pit-history.json  # FUTURO (2.7b, não existe): tempos de pit lane por pista e vazão por carro, aprendidos das paradas;
                         # hoje o modelo de perda no pit usa os padrões fixos da 2.7a (pit lane 18 s, vazão 4 L/s, pneus 8 s)
  backups\               # .pwhud automáticos (manter os últimos 10)
    antes-da-migracao\   # o arquivo bruto antes de o migrador mexer (L.29)
    versao-mais-nova\    # o arquivo de versão mais nova antes de apagá-lo ou gravar por cima (L.29)
  recordings\            # gravações .pwrec do painel de diagnóstico ("Gravar"; tocadas com --replay)
  logs\
%LOCALAPPDATA%\PitWallHUD\
  updates\               # instalador da versão nova, baixado e conferido (fora de Documentos, que pode estar no OneDrive)
```
- Com `PITWALL_DATA_DIR` (o ambiente de teste), tudo fica na pasta indicada, inclusive o `cache\` com as atualizações
  (`AppPaths.For`); a pasta padrão nem é olhada.
- Todo JSON tem `"schemaVersion"`; o `SettingsMigrator` atualiza versões antigas.
- A lista de perfis (menu de perfil, troca por carro, backup) não relê um arquivo que não mudou desde a última lista:
  o `SettingsStore` guarda cada perfil lido com a data de gravação e o tamanho do arquivo e só lê de novo o arquivo
  novo, mudado por fora ou gravado e excluído por ele (L.32, C12). Uma leitura que dá erro não fica guardada. O
  limite: um arquivo trocado por fora por outro com a mesma data de gravação e o mesmo tamanho não é relido.
- Antes de migrar um `settings.json` ou perfil de versão antiga, a cópia do arquivo como estava vai para
  `backups\antes-da-migracao\` (`settings.v1.json`, `profiles\<nome>.v4.json`), para todos; a mesma cópia
  não é feita duas vezes, e um conteúdo diferente com o mesmo nome ganha `-2`, `-3`… (L.29).
- Um `settings.json` ou perfil com `schemaVersion` maior que o do app é lido como der, uma vez só e com a mesma espera
  de um arquivo preso (a versão sai dos mesmos bytes do objeto), sem virar `.bad` se esta versão não entender um valor
  (aí o padrão fica em memória; no `settings.json`, sem a introdução). Ele fica com a versão dele em memória e o
  `SettingsStore` não grava objeto de versão mais nova. A janela avisa numa faixa no topo, com os nomes dos arquivos;
  renomear um perfil assim é recusado (o arquivo novo sairia rebaixado e o antigo seria apagado) e duplicar faz um
  arquivo novo desta versão (L.29, decisão 2 da auditoria de 23/11).
- Apagar um arquivo de versão mais nova (excluir o perfil, "Restaurar padrões") ou gravar por cima dele de propósito
  ("Restaurar padrões", importar) guarda antes a cópia bruta em `backups\versao-mais-nova\` (`settings.v3.json`,
  `profiles\<nome>.v6.json`, uma por conteúdo, como a da migração); sem a cópia, o arquivo não é apagado nem regravado.
- Backups e versão mais nova (L.29, revisão 1): um `.pwhud` **feito por esta versão** deixa de fora os perfis e o
  `settings.json` de versão mais nova que estavam na pasta (os nomes vão no manifesto, `LeftOutNewerProfiles` e
  `LeftOutNewerSettings`; o aviso de exportado diz quais), porque ela não sabe guardá-los sem rebaixar e eles continuam
  no disco. Assim ele é sempre restaurável por ela. Ao importar ou restaurar, "Substituir tudo" não apaga nem grava por
  cima de um perfil mais novo da pasta (um perfil do arquivo com o mesmo nome entra como "Nome (importado)"), e com o
  `settings.json` mais novo as configurações gerais e o nome não entram; a prévia e o aviso de restaurado dizem o que
  ficou como estava. Um `.pwhud` **feito por uma versão mais nova** (com perfil ou configurações mais novos dentro) é
  recusado inteiro, com a mensagem de arquivo inválido.
- Gravação atômica (arquivo temporário + rename), com nova tentativa: 4 vezes, 150 ms entre elas (`JsonStore.SaveAtomic`),
  no máximo ~0,5 s por arquivo na thread da interface. Se o arquivo continua preso, o `SettingsStore` avisa
  (`SaveFailed`), o log registra e a janela mostra uma faixa no topo, sem caixa modal; o que mudou fica em memória e a
  faixa some quando cada arquivo que falhou for gravado (ou excluído) com sucesso; a gravação de outro arquivo não conta
  (`SettingsStore.FailingFiles`, por arquivo; um perfil novo que não chegou a existir, ao criar, duplicar ou renomear,
  sai da lista, e o menu de perfil diz que não deu). Fechada, a faixa só volta com uma falha nova. Enquanto um arquivo
  estiver nessa lista, a gravação dele tenta uma vez só, sem espera (trocar de perfil grava dois arquivos, e com o
  arquivo preso de vez cada mudança pagaria as 4 tentativas); os outros continuam com as 4 (L.29, decisão 5; por
  arquivo desde o teste na tela de 24/11).

## Distribuição e atualização
- `build/publish.ps1` publica o app **autocontido** (win-x64, leva o .NET 10 junto: nada para instalar antes; ~157 MB
  na pasta, ~65 MB compactado), assina o .exe e as DLLs do projeto se houver certificado (`PITWALL_SIGN_THUMBPRINT`),
  gera o instalador com o Inno Setup 6 e grava o `.sha256` e o `.sig` ao lado.
- **Assinatura Ed25519 do instalador** (L.30, decisão de 2026-11-24): um par de chaves só do instalador. A privada fica no PC do Guilherme, fora do repositório e do OneDrive (padrão
  `%LOCALAPPDATA%\PitWallHUD-release\installer-private.key`, gerada uma vez com `InstallerTool installer-keygen --out
  <arquivo>`, que recusa o OneDrive e pastas de repositório e imprime só a pública); a pública fica embutida no app
  (`InstallerKeys.Production`, em `PitWall.Online`). O `publish.ps1` recebe só o caminho (`-InstallerKey`), confere
  antes do build que a privada é o par da pública do app (`InstallerTool installer-check`, em Release), assina
  (`installer-sign`) e confere o `.sig` como o app fará (`installer-verify`); sem a chave, ou com outra, não roda. A
  assinatura é sobre a mensagem `pitwall-installer-v1\n<versão>\n<SHA-256 em hexa minúsculo>` (`InstallerEd25519`), e
  não sobre o arquivo: o Ed25519 lê a mensagem duas vezes, e assinar os ~65 MB pediria o instalador inteiro na
  memória; a versão na mensagem impede servir um instalador velho, assinado de verdade, como se fosse de uma versão
  nova. O `.sig` é a assinatura (64 bytes) em base64 numa linha. A pública de produção entrou em 25/11/2026 (gerada
  pelo Guilherme; a privada fica só com ele, em `%LOCALAPPDATA%\PitWallHUD-release\`). Se a lista voltar a ter o
  marcador (`InstallerKeys.Pending`), o app recusa toda atualização e o `InstallerKeysTests` falha no build Release,
  que é o que o `publish.ps1` testa. Para trocar o par sem perder as atualizações, uma versão com as duas públicas, assinada
  com a antiga, vai antes.
- O instalador é por usuário, sem administrador (`%LOCALAPPDATA%\Programs\PitWall HUD`), em inglês, português e
  espanhol. Desinstalar tira o "Iniciar com o Windows" e o cache, e pergunta se apaga também Documentos\PitWallHUD
  (padrão Não). A desinstalação
  silenciosa nunca apaga os dados.
- Sem certificado de assinatura (decisão de 2026-10-10): o Windows mostra "Editor desconhecido" na primeira instalação,
  e quem tem o Controle Inteligente de Aplicativos ligado não consegue instalar nem abrir o app até desligá-lo. O
  "Como instalar" do repositório público explica os dois casos, com o passo a passo para desligar; o texto fica no
  `README.md` (é a página do repositório público; seções "Como instalar" e "How to install"), e as notas de cada
  release apontam para ele.
- Arquivo único, testado em 2026-10-10 e **não adotado** (código na branch `arquivo-unico`): um .exe sem DLLs nossas
  soltas, que se instala, se atualiza e se desinstala sozinho. A ideia era que o Controle Inteligente de Aplicativos
  barra as DLLs sem assinatura, mas deixa o .exe rodar. Com a proteção ligada, o Windows decide cada .exe novo por
  conta própria: builds com as mesmas opções passaram e foram barrados, e cada arquivo mantém o veredito. Como cada
  versão é um arquivo novo, não resolve. O caminho confiável sem pagar certificado seria a Microsoft Store (MSIX
  assinado pela Microsoft), ainda não avaliado.
- Releases no GitHub com a tag `v<versão>`, o instalador, o `.sha256` e o `.sig` anexados, e as notas que o `publish.ps1` gera de
  `installer/release-notes.md` (como instalar e SHA-256 já preenchidos; falta escrever o que mudou); pré-versões (`0.3.0-beta.1`, marcadas
  como pre-release) só vão para o canal Beta. O endereço da lista de releases fica em `AppLinks.Updates`.
- O app (`UpdateService`) procura 1 min depois de abrir e a cada 12 h, com "Atualizar automaticamente" ligado e fora
  do jogo; baixa para `%LOCALAPPDATA%\PitWallHUD\updates`, confere o SHA-256, a assinatura Ed25519 do `.sig` com a
  pública embutida (`UpdateClient`) e, num app assinado, que o instalador tem assinatura Authenticode válida do mesmo
  editor (camada extra). Sem o `.sig`, o instalador nem é baixado; com uma assinatura que não confere, o que foi
  baixado é apagado. Nos dois casos nada é instalado (sem cair no SHA-256 sozinho), o log diz "Instalador da versão …
  recusado", o Sobre mostra "a versão … foi recusada" com o botão "Abrir a página de download" (a página do projeto no
  site, não a da release que não passou na conferência) e a mesma versão não é baixada de novo até o app abrir de novo.
  O `.sig` fica ao lado do instalador baixado e a assinatura é conferida de novo antes de abrir o instalador, numa
  leitura só (o mesmo SHA-256 vale para o `pending.json` e para o Ed25519) e com o arquivo aberto só para leitura até
  o instalador abrir (`UpdateClient.OpenVerifiedInstaller`), para ninguém trocá-lo no meio; um
  download sem o `.sig` ao lado é descartado. Instala ao fechar o app, ao abrir com o Windows ou por "Instalar agora"
  (Sobre), nunca com o jogo aberto. Sem o automático, só procura pelo botão. No build Debug, `PITWALL_UPDATE_KEY` aceita
  a mais a pública de uma chave de teste (os roteiros de `tools/qa`); o Release ignora a variável. Fora da pasta de dados padrão (`PITWALL_DATA_DIR`,
  o ambiente de teste) o automático não age, seja qual for a opção (`AutoUpdatePolicy`, auditoria de 2026-11-23): um
  app de teste instalaria a versão pública por cima do app de verdade. O log diz "Atualização automática desligada";
  os botões do Sobre continuam, contra o `PITWALL_UPDATE_URL`.
- No build Release, `PITWALL_UPDATE_URL` só vale com HTTPS ou loopback (`AppLinks`, a mesma regra
  do `SecureUrl.IsSecure` dos endereços que vêm do servidor; decisão 15 da auditoria de 2026-11-27): com um `http://` de
  outra máquina, o app ignora a variável, usa o endereço morto (`http://127.0.0.1:1/`, e `…/releases` nas
  atualizações), **nunca a produção**, e registra "… ignorada … usando o endereço morto" no log da abertura (só o nome
  da variável). Quem define essas variáveis é sempre um teste, e um teste com o endereço errado não pode chegar ao
  servidor de verdade (decisão do Guilherme de 2026-11-28). O mesmo vale nos dois builds para um valor que nem é
  endereço (outra decisão do Guilherme de 2026-11-28): a variável que existe e é recusada, por qualquer motivo, leva ao
  endereço morto. Sem a variável, vale a produção. Fora isso, o Debug aceita qualquer endereço. O `127.0.0.1` do ambiente de teste (CI, roteiros de `tools/qa`,
  `FakeUpdateServer`, o `race-launch.ps1` em Release) vale nos dois builds.
- Uma cópia do app por vez (`SingleInstance`): abrir de novo traz a janela da que já está aberta. O instalador espera
  ela fechar pelo mesmo nome (`AppMutex`).

## Perfis
- Sem limite de perfis, para todos.
- Troca manual (atalho Ctrl+Shift+P) e **automática por carro** (regra: modelo de carro → perfil).

## Atalhos globais (padrão)
| Ação | Atalho |
|---|---|
| Modo edição | Ctrl+Shift+E |
| Esconder/mostrar todos | Ctrl+Shift+H |
| Próximo perfil | Ctrl+Shift+P |
| Standings: alternar modo multiclasse | Ctrl+Shift+M |
| Overlays 1–9 | Ctrl+Shift+1…9 |

## Regras automáticas de visibilidade (globais)
- Esconder na garagem / fora do carro (`IsOnTrack == false`)
- Esconder durante replay
- Esconder tudo quando o jogo fechar
- Usar layout de VR quando o headset estiver ativo (futuro)
Cada overlay também tem seu "Mostrar em" próprio: as marcações Treino · Quali · Corrida (L.19; `VisibilityRules.InSession`, docs/11 §Tipos de sessão), por baixo destas regras. A antiga "Mostrar só em sessões de corrida" saiu na L.19 (decisão de 2026-11-17): é a marcação Corrida sozinha.

## Vários jogos no futuro
`ITelemetryConnector { string GameId; bool IsRunning; event SnapshotReady; Capabilities Caps; ScreenRect? FindGameWindow(); }`. `Capabilities` diz o que existe (iRating, licença, composto de pneu, flags por carro…). As telas escondem opções cujos dados o jogo atual não fornece.

`FindGameWindow` (L.20, "Tela dos overlays", `docs/11` §Monitores): o retângulo da janela do jogo em pixels físicos, ou nulo (jogo fechado ou minimizado; gravação e prévia não têm janela, e a interface já responde nulo por padrão). Só o conector sabe qual é a janela (no iRacing, a principal do processo do simulador, `GameWindow`); o resto do app recebe um `ScreenRect` neutro, e a conta da tela fica no `PlacementMath`. Custa alguns milissegundos (a lista de processos): o app chama ao conectar (até 5 vezes, a cada 2 s, pelo `OverlayScreenService`), quando um overlay sem posição salva aparece, quando a pessoa abre a escolha da tela e ao abrir a tela de configurar de um overlay sem posição salva que não está na tela (a escala da pílula "Tela", guardada por 5 s no `OverlayManager`, com o relógio injetável; trocar a tela dos overlays descarta a guardada), nunca na thread de telemetria nem a 60 Hz. Com `PITWALL_SDK_SUFFIX` (desenvolvimento), procura a janela "PitWallSimGame" + sufixo do `tools/qa/fake-game.ps1`.

## Desempenho — metas
- CPU < 10 % de um núcleo (média), com os 9 overlays (decisão de 2026-11-14). "% de um núcleo" é a % de todos os núcleos vezes o número de núcleos lógicos; 10 % de um núcleo é cerca de 1 % no Gerenciador de Tarefas de um i5 de 10–12 threads. O `tools/qa/perf.ps1` e o `race-shots.ps1` mostram as duas medidas.
- RAM < 80 MB (conjunto de trabalho privado, como no Gerenciador de Tarefas), pela **média** da medição, como a CPU; a máxima aparece junto, só como informação (decisão 25 da auditoria de 2026-11-27). O `tools/qa/perf.ps1` dá PASSOU ou FALHOU contra as duas médias, e o comando fixo da medição está no `tools/qa/README.md` › Medição de desempenho.
- As metas de CPU e RAM valem para a grade de 32 carros, com tudo ligado (decisão de 2026-11-14). A grade de 60 carros (corridas de 60 existem) é medida e registrada como pior caso, sem meta própria; a otimização da memória olha os dois números.
- As metas valem para o app como o usuário o usa, **sem gravação** (decisão do Guilherme de 2026-11-28): a gravação `.pwrec` é ferramenta de diagnóstico e fica desligada para o usuário. O custo dela é medido e registrado à parte (o `perf.ps1 -Record` sai "SEM META"), e reduzi-lo é item para depois da 0.1.0. Na corrida de conferência, os primeiros 10 min ficam sem gravação (`race-launch.ps1 -RecordAfter 600`, o padrão), e o `race-shots.ps1 -Data` separa esse trecho.
- Alocação por quadro nos loops de 60 Hz dentro de um orçamento medido: o snapshot imutável é novo a cada quadro de propósito; o resto usa arrays reaproveitados. O orçamento do conector é de 8 KB por quadro com 32 carros (decisão de 2026-11-14), conferido pelo teste `SnapshotAllocationTests.Connector_frame_with_32_cars_stays_within_allocation_budget` (`tests/PitWall.Connectors.IRacing.Tests`). Medido em 2026-11-14: 5,4 KB por quadro (~323 KB/s a 60 Hz); cada carro custa ~152 bytes, e uma grade de 60 carros dá 9,5 KB (fora do teste, só registrado). O resto do quadro, os acompanhamentos do `SnapshotTrackers`, tem o teto de 1.250 bytes por quadro (L.29, `Trackers_on_every_frame_with_32_cars_stay_within_allocation_budget`, com os 32 carros andando por uma volta inteira): medido em 2026-11-24, 831,7 bytes, quase tudo a foto do `RaceTracker` (~5 KB a 10 Hz, imutável de propósito); o `TrackMapTracker` não aloca nada com o traçado pronto (antes, 616 bytes por quadro) e o `SectorTimesTracker` só quando um setor fecha (0,8 bytes por quadro em média; antes, 113). Os testes de alocação rodam sem a coleta concorrente (`ConcurrentGarbageCollection=false` nos projetos de teste, pelo `Directory.Build.props`; o app continua com ela): no .NET 10, cada coleta de fundo soma até ~8 KB ao `GC.GetAllocatedBytesForCurrentThread` de outra thread sem alocação nenhuma, e os testes de "não aloca" falhavam às vezes na solução inteira (decisão de 2026-11-19, [nota](diario/2026-11-19-testes-alocacao.md)).
- Medir com o painel "CPU · RAM" exibido no rodapé do menu (o rodapé mostra a % de todos os núcleos; multiplique pelos núcleos lógicos para a % de um núcleo).
- Medido em 2026-10-09 (Release, 8 overlays no `SdkSimulator`, app na bandeja): CPU 0,3–0,4%; memória como no Gerenciador de Tarefas (conjunto de trabalho privado) 56–74 MB. O rodapé e o log (uma linha por minuto, `MemoryMonitor`) mostram essa métrica.
- Medido em 2026-10-10 (Release, 8 overlays no `SdkSimulator`, app na bandeja, 30 min): CPU 0,45–0,5% dos 16 núcleos lógicos deste PC (máx 0,65%); memória privada 60–81 MB, média 75 MB, estável do minuto 8 ao 30 (heap 19–24 MB, 43 MB comprometidos); alocação 2,7–4,0 MB/s com 10–16 coletas gen0 por minuto. Uma medição de 10 min deu 0,15% e 57–66 MB, sem causa achada para a diferença. A memória fica no limite da meta: se crescer, o próximo passo é baixar o que as tabelas alocam a cada atualização.
- Medido em 2026-10-23 com o `SdkSimulator --drivers 32` (Release, `tools/qa/perf.ps1`), que reproduziu a corrida de 2026-10-15 (95–128 MB e ~10 MB/s de alocação). Com os 8 overlays, todas as colunas e opções e todos os 32 carros na tabela: antes 1,9% de CPU, 96 MB e 13–15 MB/s; depois 0,9%, 75 MB e 5 MB/s. Duas causas, as duas no Standings e no Relative: (1) a cada ultrapassagem a lista era limpa e readicionada, e o WPF recriava o visual de todas as linhas (com 32 carros, ~5 MB/s e layout contínuo mesmo com a tabela a 1 Hz); agora as linhas são movidas (`CollectionSync`); (2) o gap e o intervalo com 3 casas mudavam a cada quadro, e cada texto novo custa um relayout (~0,28 MB por atualização de 32 linhas); agora mudam ~2 vezes por segundo (Relative ~4), o resto da linha segue a taxa. Só o Standings com 32 carros: de 8,9 para 2,7 MB/s e de 1,1% para 0,36% de CPU. Perfil padrão com 12 carros: 0,24%, 56 MB, 2 MB/s.
- Medido em 2026-11-14 (L.2; `tools/qa/perf.ps1 -Profile all -InputsSplit -Drivers 32 -Seconds 600`, Release, 16 núcleos lógicos, os 9 overlays com todas as colunas e opções, o Inputs separado em 3 janelas, tabelas a 10 Hz, app na bandeja): CPU média 0,54 % de todos os núcleos (máx 0,62 %), ou 8,60 % de um núcleo (máx 9,99 %), dentro da meta. Memória (conjunto de trabalho privado) mín 76 / média 85 / máx 93 MB, **acima da meta de 80 MB**: falta otimizar, overlay por overlay, antes do lançamento (item próprio no roadmap). Privada 103–120 MB; heap 15,5–19,6 MB (34–44 MB comprometidos). Alocação 2,7 MB/s no primeiro meio minuto, ~4,8–5,1 MB/s até ~5 min e ~6,5–6,8 MB/s do minuto 5 ao 10, sem causa achada (provavelmente a fase da corrida do simulador); 12–28 coletas gen0 por minuto. Contra 2026-10-23 (8 overlays, Inputs junto): CPU 0,9 → 0,54 %, memória 75 → 85 MB, alocação 5 → até 6,8 MB/s. Pior caso, 60 carros (`-Drivers 60`, mesma configuração, sem meta própria): CPU média 0,67 % de todos os núcleos (máx 0,82 %), ou 10,75 % de um núcleo (máx 13,09 %); memória mín 98 / média 104 / máx 108 MB (privada ~134 MB no fim, heap 20–29,5 MB); alocação ~4 MB/s no primeiro meio minuto, ~7 MB/s até ~5 min e ~10 MB/s do minuto 5 ao 10, com 16 → 26–28 → 36–38 coletas gen0 por minuto. O salto de alocação perto dos 5 min aparece nas duas grades: aponta para algo que muda na corrida do simulador e fica para a otimização da memória.
- Medido em 2026-11-14 (L.8; mesmo comando e configuração da L.2, Release, commit `910e0cd`, sem avisos nem erros no log), depois do orçamento da gen0, dos mapas oficiais lidos em fluxo e do Standings e do Relative sem refazer textos: com 32 carros, CPU média 0,49 % de todos os núcleos (máx 0,59 %), ou 7,82 % de um núcleo (máx 9,37 %); memória (conjunto de trabalho privado) mín 66 / média 69 / máx 76 MB, **dentro da meta de 80 MB**; privada ~93–98 MB; heap 14–19 MB (28–32 MB comprometidos); alocação ~4,0–4,5 MB/s até ~5 min e ~5,9–6,3 MB/s depois; coletas gen0 28 → 50–56 → 68–74 por minuto (o runtime lê o `Gen0MaxBudget`). Pior caso, 60 carros: CPU 0,61 % (máx 0,74 %), ou 9,78 % de um núcleo (máx 11,90 %); memória 86 / 94 / 103 MB; privada ~113–127 MB; heap 20–29 MB (32–40 MB comprometidos); alocação ~6,0–6,6 → ~8,9–9,4 MB/s; coletas gen0 36 → 70–80 → 104–112 por minuto. Contra a L.2: 32 carros 85 → 69 MB e 8,6 → 7,8 % de um núcleo; 60 carros 104 → 94 MB e 10,75 → 9,8 %. O salto de alocação perto dos 5 min continua, menor (32 carros: ~4,4 → ~6,1 MB/s), sem impedir a meta; a causa provável é a primeira volta válida do jogador no simulador, quando Combustível, Delta e Setores passam a calcular estratégia e referências ([nota](diario/2026-11-14-l8-memoria.md)).
- Medido em 2026-11-14 (L.9; `tools/qa/perf.ps1 -Profile all -Drivers 32 -Seconds 360`, Release, commit `c43a12a`, sem avisos nem erros no log), com o Mapa nos padrões novos (próximas curvas, redonda, 400 m, carro ao lado na borda); o traçado aparece perto dos 150 s, porque a pista do simulador não tem mapa oficial: CPU média 0,47 % de todos os núcleos (máx 0,60 %), ou 7,50 % de um núcleo (máx 9,53 %); memória (conjunto de trabalho privado) mín 67 / média 70 / máx 77 MB, dentro da meta; heap 14–18,6 MB; alocação ~4,0–4,9 MB/s; coletas gen0 48–58 por minuto. Contra a L.8 (Mapa antigo, pista inteira): 7,8 → 7,5 % de um núcleo e 69 → 70 MB, sem subida depois que o traçado aparece e o trecho passa a ser redesenhado; sem o Inputs separado e em 6 min, contra 10 min com o Inputs separado na L.8; a comparação é indicativa — a medição completa fica para a corrida de conferência (L.1) ([nota](diario/2026-11-14-l9-implementacao.md)).
- Medido em 2026-11-28 (L.35, parte do simulador; o comando fixo `tools/qa/perf.ps1 -Profile all -InputsSplit -Drivers 32 -Seconds 600 -YamlEvery 5`, Release, commit `75a6676`, 16 núcleos lógicos, 11/11 overlays visíveis em todas as amostras, nenhum perfil recusado): CPU média 7,96 % de um núcleo (máx 12,36 %), memória (conjunto de trabalho privado) mín 67 / média 72 / máx 79 MB, **PASSOU**. 60 carros (sem meta): 8,47 % (máx 11,64 %) e 88 / 93 / 95 MB. Com `-Record` (o custo da gravação, sem meta; `.pwrec` de 21,9 MB em 10 min): 8,43 % (máx 10,93 %) e 79 / 84 / 91 MB, uns 12 MB a mais que sem gravação. Contra a L.8 e a L.9 (7,8 % e 69 MB): subiu um pouco, dentro da meta sem gravação ([nota](diario/2026-11-27-l37-preparar-corrida.md), "Medição da L.35 (simulador)").
- Orçamento da gen0 do GC em 5 MB (L.8, decisão de 2026-11-14): `System.GC.Gen0MaxBudget` no `PitWall.App.csproj`, que vai para o `PitWallHUD.runtimeconfig.json` (o `GcBudgetConfigTests` confere). Sem ele, o GC de estação usa um orçamento que cresce com o cache L3 (~16 MB num Ryzen 7 7700X), e o espaço inteiro fica no conjunto de trabalho: no raio-x do Standings com 32 carros, o GC tinha 35,8 MB para 11,7 MB de objetos vivos ([nota](diario/2026-11-14-l8-memoria.md)). A opção existe no GC do .NET, mas fora da documentação pública; a página oficial não tem equivalente para o GC de estação, e o `HeapHardLimit` só chega perto como teto rígido (falta de memória se o heap passar dele). Num console de teste (15 MB vivos, ~5,9 MB/s): 44,0 → 30,0 MB de conjunto privado; 23 → 71 coletas gen0 por minuto; pausa total 0,17 → 0,07 ms por segundo. Com o app, a medição da L.8 (linha acima) mostrou 68–74 coletas gen0 por minuto com 32 carros, sinal de que o runtime lê a opção.
- O SessionInfo do jogo é recortado antes do parse e relido só quando o recorte muda (2026-11-14, depois da corrida de conferência em Oulton Park, 33 carros, Release: memória 88/107/127 MB no jogo contra 67/70/77 MB no simulador). No jogo, o YAML volta a cada ~5 s (198 vezes na corrida, 259 em 30 min; o simulador publicava uma vez só) e chega a 81 KB, e 251 de 258 trocas davam a mesma sessão: o que muda são os `ResultsPositions`, o `CarSetup`, o `CameraInfo`, as temperaturas e os contadores de incidente. Antes, cada troca fazia o parse do YAML inteiro na thread de telemetria: ~6 MB alocados em 11–31 ms, mais que o orçamento da gen0 (5 MB), o que levava a árvore do YAML para a gen1/gen2 e o heap a 40–46 MB até a próxima coleta completa, e 1 ou 2 quadros perdidos a cada ~5 s. Agora (`Session/SessionInfoYamlFilter.cs`, `SessionInfoCache.cs`): (1) o YAML é decodificado e recortado em buffers reaproveitados, linha a linha com spans, só com as chaves que o `SessionInfoDocument` lê (a árvore sai das próprias classes; campo novo lá entra no recorte sozinho), já com os textos livres entre aspas; (2) recorte igual ao anterior: nada mais é feito e a **mesma instância** de `SessionInfo` segue, então o `.pwrec` não ganha outra sessão nem o YAML é regravado; (3) recorte novo: parse fora da thread de telemetria (acima). Medido nos testes com o YAML de 81 KB: o reenvio igual aloca 0 bytes (teto de 1 KB no `SessionInfoCacheTests`); o parse do recorte (17 KB) aloca 1,12 MB em ~8 ms, contra 5,99 MB em 29–36 ms do YAML inteiro (teto de 2 MB). Sem o jogo, `SdkSimulator --yaml-every 5` reenvia o YAML como o jogo (68 KB com 32 carros) ([nota](diario/2026-11-14-memoria-sessioninfo.md)).
- Os mapas oficiais de pista (`OfficialTrackMaps`) não ficam todos na memória: o arquivo embutido é lido em fluxo a cada pista nova, e só o traçado da última pista procurada fica guardado (antes eram os ~215 traçados, ~2,1 MB de heap para sempre, mesmo com o Mapa desligado).
- Standings e Relative não formatam de novo o que não mudou: cada célula guarda o valor bruto e o texto (`CachedText`, em `PitWall.Core.Formatting`) e só cria a string quando o valor, o formato ou o idioma mudam. A lista de itens pedidos, as chaves das linhas, o conjunto do `CollectionSync` e os pincéis (pneu de chuva, selos de status, cores por volta e destaque no Relative) são reaproveitados; antes eram recriados a cada atualização, e um pincel novo fazia o WPF redesenhar a linha mesmo com a mesma cor (L.8).
- Os overlays desenham sempre por software (`OverlayRendering`), e a janela de configurações também, por padrão (Configurações › Desempenho › Aceleração por GPU). Pela GPU, o driver de vídeo reservava ~75 MB no processo, sem diferença de CPU.
- Alocação: ~300 KB/s só lendo o jogo (o snapshot imutável por quadro); Standings e Relative ~700 KB/s cada (remontam as linhas a 10 Hz); Inputs ~600 KB/s (gráfico redesenhado a 60 Hz, com no máximo um ponto por pixel). O heap gerenciado fica em 10–15 MB, com 15 coletas rápidas por minuto.
