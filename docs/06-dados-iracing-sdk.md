# 06 · Dados do iRacing (SDK)

> **Importante:** os nomes abaixo são os mais usados pela comunidade. **Confirme cada um** na documentação oficial do SDK do iRacing e no leitor próprio (`Sdk/SdkLayout.cs` e `SnapshotBuilder.cs`; o IRSDKSharper foi recusado em 2026-10-08, ver abaixo) antes de implementar — alguns mudam entre versões e alguns têm grafia peculiar (ex.: `LapDeltaToSessionLastlLap`). Itens marcados com (verificar) são os de maior incerteza.

## Implementação (Etapa 1)
- **Leitor próprio** em `PitWall.Connectors.IRacing` (sem IRSDKSharper: ela é **GPL v3**, o que obrigaria o app inteiro a ser GPL). Layout da memória em `Sdk/SdkLayout.cs`; YAML com YamlDotNet (MIT).
- Antes de ler o YAML, ele é recortado só com as chaves que o app usa, e os campos de texto livre (nomes, equipes, pista) são postos entre aspas: o iRacing não escapa `:` `#` `'` e isso quebra o YAML (`Session/SessionInfoYamlFilter.cs`). Com o recorte, um texto quebrado numa seção que o app não lê (câmeras, rádio, acerto) não derruba mais o YAML inteiro.
- Nomes de variáveis em `SnapshotBuilder.cs`; variável que não existir vira campo nulo, sem erro.
- Pontos ainda **a confirmar com o jogo** (marcados "verificar" no código): embreagem invertida, `QualifyResultsInfo` com posições a partir de 0, país do piloto (`FlairName`, a confirmar: toda gravação de diagnóstico agora guarda o YAML de cada sessão ao lado do `.pwrec`).
- Sem o jogo: `tools/SdkSimulator [segundos] [velocidade]` cria a mesma memória com uma corrida inventada (com o jogo aberto, defina `PITWALL_SDK_SUFFIX=-sim` para o simulador e o app, e eles usam outro nome de memória; `PITWALL_DATA_DIR=<pasta>` faz o app usar outra pasta de dados, para testar sem mexer nos perfis de verdade); `PitWallHUD.exe --replay arquivo.pwrec` reproduz uma gravação; `--debug` abre o painel de diagnóstico (também Ctrl+Shift+D).

### Implementação (Etapa 7) — suposições a conferir no jogo
- **`YawNorth`**: tratado como 0 = norte, crescendo no sentido horário (leste = 90°). É a base do Mapa da pista (integra `Speed` × direção) e do vento relativo. Se o mapa sair espelhado, o sentido é o contrário: trocar em `TrackMapTracker` (e no vento).
- **`WindDir`**: a seta do vento aponta para `WindDir − YawNorth`. Falta confirmar se o jogo dá a direção de onde o vento vem ou para onde vai.
- **`SteeringWheelAngle`**: positivo = volante para a esquerda (o desenho gira no sentido anti-horário).
- **TC**: o SDK não informa a atuação do controle de tração, só a regulagem `dcTractionControl`. Desde 2026-11-14 o Inputs mostra essa regulagem como o nível ("TC 3"); sem a variável (carro sem TC) ou com 0, a pílula fica apagada com um ×.
- **`CarLeftRight`**: 0 desligado, 1 livre, 2 esquerda, 3 direita, 4 os dois lados, 5 dois à esquerda, 6 dois à direita.
- **Deltas**: só valem com o `_OK` correspondente; o app não calcula referência própria (desde 2026-11-14). O significado de cada variável, conferido no jogo, está logo abaixo.

### Conferido no jogo (2026-11-14 · corrida de conferência, Oulton Park, Mercedes-AMG GT3, 33 pilotos)
Referência implícita = tempo da volta − delta, no último quadro antes da linha, nas voltas 3 a 6 da corrida.
- **`LapDeltaToBestLap`**: contra a sua melhor volta limpa no **evento**. Na corrida, comparava com a da classificação (1:41,081; implícita 101,05–101,10) e o `_OK` já vinha ligado desde a largada. É o "Sua melhor no evento" do Delta.
- **`LapDeltaToSessionBestLap`**: contra a sua melhor volta limpa **nesta sessão** (103,43 na corrida; o `LapBestLapTime` dava 103,448). É o que o painel do carro mostrava, e o "Sua melhor na sessão" do Delta. Fica com o `_OK` desligado até a primeira volta limpa da sessão.
- **`LapDeltaToSessionLastlLap`**: contra a sua **última volta limpa**, não a última volta: nas voltas 5 a 7 continuava em 103,43 (a volta 3), porque as voltas 4 a 6 tiveram saída de pista. É o "Última volta limpa" do Delta.
- **`LapBestLapTime`**: a sua melhor volta limpa da sessão; chega 0,3–0,8 s depois da linha, junto com o `LapLastLapTime`. Uma volta com saída de pista, mesmo de 0,1 s, não conta (a de 1:40,017 da classificação ficou de fora).
- Depois de uma saída de pista longa o jogo pode **desligar o `_OK` e voltar com o delta zerado** (volta 7: desligado entre 8,6 % e 13,8 %). O resto da volta fica relativo ao ponto em que voltou.
- **`LapDistPct`** pode vir **−0,0000** no primeiro quadro depois da linha (também o `CarIdxLapDistPct`: em Oulton, na volta 6, e em Winton, −0,0001 ao cruzar a linha dentro do pit lane). O Delta e, desde 2026-11-15, o Setores tratam até −0,001 como a linha.
- **`FuelUsePerHour`** é instantâneo: foi de 0 a 150 L/h no mesmo carro e na mesma volta. Não serve para média.
- **`FuelLevel`** é limpo: a única subida foi o reabastecimento, de cerca de 0,04 L por quadro.
- **`PitSvFlags` e `PitSvFuel`** (lidos na gravação em 2026-11-15, para o menu de pit do Combustível, docs/05 §5.1.9): `PitSvFuel` vem em **litros** e, no padrão do jogo, é o tanque cheio (106 L, o mesmo valor do tanque depois do reabastecimento). O bit 0x10 (`Fuel`) é o "abastecer" marcado: na largada vinha marcado, com os quatro pneus e o vidro. Na parada, cada serviço se desmarca quando termina (o combustível quando o tanque chegou a 106 L, depois os pneus um a um), e o `PitSvFuel` **continua em 106** com o combustível desmarcado; na saída do pit lane o jogo marca tudo de novo. Fora do carro (fora do mundo) vem tudo zerado. No treino de Winton (2026-11-14), `PitSvFuel` veio 44,987 (não é inteiro). Sem as duas variáveis (o `SdkSimulator` não as cria), o conector deixa o pedido de pit nulo.

### Luzes de troca (lidas nas gravações de 2026-11-14, em 2026-11-15)
Os YAMLs guardados ao lado das gravações das duas corridas de conferência trazem as luzes de troca do carro do jogador em `DriverInfo`, iguais no treino, na quali e na corrida. O RPM (`RPM`) de cada quadro veio das gravações `.pwrec`, lidas por um programa no scratchpad (só leitura), com o carro na pista.
- **Mercedes-AMG GT3 2020, Oulton Park:** `DriverCarIdleRPM` 1447, `DriverCarSLFirstRPM` 6600, `DriverCarSLShiftRPM` 7200, `DriverCarSLLastRPM` 7320, `DriverCarSLBlinkRPM` 7777, `DriverCarRedLine` 7900. O RPM chegou a 7937 (no limitador, em 1ª); as trocas para cima saíram com mediana de cerca de 7000 (2ª→3ª 7006, 3ª→4ª 7005; 47 e 60 trocas), perto do ponto de troca. 15 % dos quadros acima da primeira luz, 2,8 % acima do ponto de troca, 0,5 % acima do pisca.
- **Mazda MX-5 Cup, Winton (treino):** `DriverCarIdleRPM` 875, `SLFirst` 5600, `SLShift` 7200, `SLLast` 7200, `SLBlink` 7700, `DriverCarRedLine` 7525. O pisca fica **acima do limite**: o RPM não passou de 7484, então ele nunca pisca, e a barra fica vermelha a partir de 7200. As trocas saíram com mediana de 7136 a 7284 (1ª→2ª, 2ª→3ª, 3ª→4ª), em cima do ponto de troca. 25 % dos quadros acima da primeira luz, 1,7 % acima do ponto de troca.
- Não foi conferido se o jogo publica luzes de troca diferentes por marcha: o app usa os valores do SessionInfo, um conjunto por carro. As gravações antigas (`.pwrec` de antes de 2026-11-15) não guardam as luzes de troca, então a barra não aparece no `--replay` delas; o `SdkSimulator` publica os valores da Mercedes.

### Conferido no jogo (2026-10-08 · treino, Oulton Park, BMW M2, 60 inscritos)
- Pilotos, números, iRating, licença, classe e ordem de posições batem com os resultados do jogo; combustível e tanque batem com o menu de combustível.
- **Treino/classificação/warmup:** `CarIdxF2Time` traz o **melhor tempo de volta** de cada carro (é por ele que o jogo ordena), não a distância para o líder. `CarIdxBestLapTime` vem −1 para quem está na garagem. O conector usa o F2Time como melhor volta e calcula o gap como diferença para a volta mais rápida.
- **Quem está na garagem** aparece com `CarIdxTrackSurface = NotInWorld` e `CarIdxLap = −1`. Em treino isso **não é desconexão** (importa para o status DC da Etapa 2).
- Sem volta válida, a posição do jogador é 0 (o jogo mostra "--").
- Ainda falta conferir numa corrida: F2Time como gap para o líder, embreagem, `QualifyResultsInfo`.

## Como o SDK funciona
- Memória compartilhada do Windows (`Local\IRSDKMemMapFileName`) + evento de dados novos (`Local\IRSDKDataValidEvent`), 60 Hz.
- Dois tipos de dado:
  1. **Telemetria** (variáveis numéricas, muitas como array por carro `CarIdx*` com 64 posições).
  2. **SessionInfo** (texto YAML; contador `SessionInfoUpdate`). Visto na corrida de 2026-11-14 em Oulton Park (33 carros): o jogo publica um YAML novo **a cada ~5 s** (198 vezes na corrida), com até 81 KB, quase sempre só com `ResultsPositions`, `CarSetup`, `CameraInfo`, temperaturas e contadores de incidente diferentes (251 de 258 trocas davam a mesma sessão). Por isso o app recorta o YAML e só o lê de novo quando o recorte muda (`docs/01` §Desempenho).
- Só leitura. Não há como alterar o jogo (e o app não deve tentar).

## Telemetria — jogador
| Uso no app | Variável |
|---|---|
| Combustível atual (L) | `FuelLevel` |
| Combustível % | `FuelLevelPct` |
| Consumo instantâneo (lido, mas fora do consumo médio desde 2026-11-14) | `FuelUsePerHour` (kg/h; converter com `DriverCarFuelKgPerLtr`) |
| Acelerador / freio / embreagem | `Throttle`, `Brake`, `Clutch` (embreagem pode vir invertida: 1 = solta; verificar) |
| Setores da pista | `SplitTimeInfo.Sectors[]` no SessionInfo: `SectorNum`, `SectorStartPct` (verificar numa sessão real o formato e se a lista vem em todas as pistas) |
| Volante | `SteeringWheelAngle` (rad); `SteeringWheelAngleMax` (rad, o batente do carro para cada lado; verificar se é de um lado ou de batente a batente) |
| Marcha / velocidade / RPM | `Gear`, `Speed` (m/s), `RPM` (a barra de RPM do Inputs, com as luzes de troca do SessionInfo) |
| ABS ativo | `BrakeABSactive` (verificar) |
| Nível de TC (Inputs) | `dcTractionControl` (float; a regulagem do controle de tração, não a atuação, que o SDK não informa). Só existe em carros com TC: ausente, `Find` devolve uma variável vazia e a leitura dá nulo (`PlayerState.TractionControlLevel` nulo = sem TC). Arredondado para o inteiro mais próximo; 0 = desligado (`Core/Calc/TractionControl.cs`). O `dcTractionControl2` de alguns carros fica de fora. Verificar no jogo o valor de um carro com TC e de um sem |
| Volta atual / completadas / posição na volta | `Lap`, `LapCompleted`, `LapDistPct` |
| Tempos | `LapCurrentLapTime`, `LapLastLapTime`, `LapBestLapTime` |
| Deltas | `LapDeltaToBestLap`, `LapDeltaToSessionBestLap`, `LapDeltaToSessionLastlLap`, `LapDeltaToOptimalLap` (+ `_OK`) |
| No carro / garagem | `IsOnTrack`, `IsInGarage`, `IsOnTrackCar` |
| Replay | `IsReplayPlaying` |
| Incidentes | `PlayerCarMyIncidentCount`, `PlayerCarTeamIncidentCount` |
| Menu de pit | `PitSvFlags` (bits: pneus LF/RF/LR/RR 0x01–0x08, combustível 0x10, vidro 0x20, fast repair 0x40), `PitSvFuel` (litros, mesmo com o combustível desmarcado); `PlayerState.PitService` nulo sem as variáveis. O Combustível compara com a caixa de pit (docs/05 §5.1.9) |
| Carros ao lado (radar) | `CarLeftRight` |
| Orientação | `YawNorth`, `Yaw` |
| Composto do jogador | `PlayerTireCompound` (verificar) |

## Telemetria — sessão e clima
| Uso | Variável |
|---|---|
| Tempo restante | `SessionTimeRemain` |
| Voltas restantes | `SessionLapsRemainEx` |
| Estado / bandeiras | `SessionState`, `SessionFlags` |
| Hora no jogo | `SessionTimeOfDay` |
| Temp. pista / ar | `TrackTempCrew` (ou `TrackTemp`), `AirTemp` |
| Vento | `WindVel` (m/s), `WindDir` (rad) |
| Umidade | `RelativeHumidity` |
| Céu / neblina | `Skies`, `FogLevel` |
| Chuva / pista molhada | `Precipitation`, `TrackWetness` (verificar disponibilidade) |

## Telemetria — todos os carros (`CarIdx*`, índice = CarIdx)
| Uso | Variável |
|---|---|
| Voltas / posição na volta | `CarIdxLap`, `CarIdxLapCompleted`, `CarIdxLapDistPct` |
| Posição geral / na classe | `CarIdxPosition`, `CarIdxClassPosition` |
| Gap para o líder | `CarIdxF2Time` |
| Tempo estimado neste ponto | `CarIdxEstTime` |
| Última / melhor volta | `CarIdxLastLapTime`, `CarIdxBestLapTime` |
| No pit lane | `CarIdxOnPitRoad` |
| Superfície (pista, fora, pit, fora do mundo) | `CarIdxTrackSurface` |
| Bandeiras por carro | `CarIdxSessionFlags` (black, blue, repair…) |
| Composto de pneu | `CarIdxTireCompound` |
| Fast repairs usados | `CarIdxFastRepairsUsed` |
| Carro do jogador | `PlayerCarIdx` |

## SessionInfo (YAML)
| Uso | Caminho |
|---|---|
| Pista | `WeekendInfo.TrackDisplayName`, `TrackConfigName`, `TrackLength`, `TrackID` (escolhe o mapa oficial embutido) |
| Nº de classes | `WeekendInfo.NumCarClasses` |
| Sessões | `SessionInfo.Sessions[].SessionType`, `SessionLaps`, `SessionTime`, `ResultsPositions[]` (posição de largada, voltas, tempos) |
| Pilotos | `DriverInfo.Drivers[]`: `CarIdx`, `UserName`, `AbbrevName`, `Initials`, `TeamName`, `CarNumber`, `CarClassID`, `CarClassShortName`, `CarClassColor`, `CarScreenName`, `CarScreenNameShort`, `IRating`, `LicString`, `LicColor`, `IsSpectator`, `CarIsPaceCar` |
| País do piloto | `FlairName` (nome em inglês, ex.: "Brazil" → BRA pela tabela de países do .NET); reserva `ClubName` quando é um país. Coluna some se ninguém tiver país. (verificar com o YAML salvo junto da próxima gravação) |
| Tanque | `DriverInfo.DriverCarFuelMaxLtr`, `DriverCarMaxFuelPct`, `DriverCarFuelKgPerLtr` |
| Luzes de troca (barra de RPM do Inputs) | `DriverInfo.DriverCarIdleRPM`, `DriverCarRedLine`, `DriverCarSLFirstRPM`, `DriverCarSLShiftRPM`, `DriverCarSLBlinkRPM` (RPM do carro do jogador; conferidas nas gravações de 2026-11-14, na seção "Luzes de troca" acima). O `DriverCarSLLastRPM` (a última luz) fica de fora: a barra não usa. Montadas e conferidas por `ShiftLight.Create` (docs/05 §5.22); sem a primeira luz ou o ponto de troca, `PlayerCarInfo.ShiftLights` fica nulo e a barra não aparece |
| Carro do jogador | `DriverInfo.DriverCarIdx` |
| Limite de incidentes | `WeekendInfo.WeekendOptions.IncidentLimit` |

Filtrar pace car e espectadores de todas as listas.

`IRating` 0 ou 1 com `LicString` "R 0.00" ou "R 0.01" é preenchimento: a IA (corrida em Oulton Park, 2026-11-14) e a sessão de teste (2026-10-08). O conector deixa os dois nulos (`SessionInfoParser.DriverLicense`), e a sessão fica "sem rating" para as tabelas (docs/05 §5.17).

O que o app lê de fato está no `Session/SessionInfoDocument.cs`, e o recorte (`SessionInfoYamlFilter`) guarda só essas chaves: para usar um campo novo da tabela, ele entra no `SessionInfoDocument` e passa a ser recortado junto. Hoje ficam de fora, entre outros, `ResultsPositions[]` (a posição de largada vem da volta de apresentação e do `QualifyResultsInfo`), `NumCarClasses` (as classes saem dos pilotos), `LicColor`, `CameraInfo`, `RadioInfo` e `CarSetup`.

## O que NÃO existe ao vivo (não prometer)
- Incidentes dos outros pilotos.
- Desgaste/temperatura de pneu dos outros (os do jogador só atualizam no box).
- Regras da liga (parada obrigatória) → opção manual por série.
- Logos de fabricantes como imagem → o jogo não tem (vem tudo empacotado em `.dat`): vão embutidas no app (docs/02 §Ícones); fallback: iniciais.

## Ferramenta de gravação (tools/ReplayRecorder)
Implementado: formato `.pwrec` (MessagePack + LZ4; SessionInfo gravado só quando muda), 20 Hz por padrão, em `Documents\PitWallHUD
ecordings`. Gravar pelo painel de diagnóstico do app ou `ReplayRecorder record`; `ReplayRecorder info arquivo.pwrec` resume uma gravação.
Gravar `RaceSnapshot` serializados (ex.: MessagePack) a 10–60 Hz durante corridas reais e reproduzir no app sem o jogo aberto. Essencial para desenvolver e testar overlays e cálculos (inclui cenários: multiclasse, pit stops, chuva, corrida por tempo, sem parada).
