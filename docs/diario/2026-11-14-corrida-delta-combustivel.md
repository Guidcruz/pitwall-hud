# Delta e Combustível corrigidos pela corrida de Oulton Park (2026-11-14)

Branch `etapa/corrida-delta-combustivel`. Ligada ao L.1 do roadmap (a caixa continua aberta). Decisões do Guilherme
do mesmo dia nas duas linhas novas de `docs/decisoes.md`; as propostas da implementação foram confirmadas por ele em 2026-11-15 (linha nova do mesmo arquivo). A base é a gravação da corrida de conferência (Release, 33
pilotos, Mercedes-AMG GT3) e a investigação do Orquestrador sobre ela.

## Delta
- **O que as variáveis querem dizer** (conferido na gravação, `docs/06`): `LapDeltaToBestLap` compara com a sua
  melhor volta limpa no evento (a da classificação, 1:41,081); `LapDeltaToSessionBestLap`, com a sua melhor volta
  limpa na sessão (103,43; a do painel do carro); `LapDeltaToSessionLastlLap`, com a última volta limpa, não a
  última volta.
- **"Comparar com"** (`DeltaReference`): `EventBest` ("Sua melhor no evento"), `SessionBest` ("Sua melhor na sessão",
  o padrão novo) e `LastCleanLap` ("Última volta limpa"). A "Melhor da classe" saiu, e com ela o perfil a cada 1 % de
  todos os carros (`LapProfile`, `ClassBest`, `ITelemetrySource.ClassBestLap`). O `DeltaReferences` ficou só com o
  delta do jogo, a referência implícita e a volta prevista, todos no Core.
- **Perfil antigo:** o `JsonStringEnumConverter` jogava o perfil inteiro em ".bad" com um nome de enum que deixou de
  existir. O `DeltaSettings.Reference` ganhou o `DeltaReferenceJsonConverter`: lê pelo nome (sem diferenciar
  maiúsculas) e devolve `SessionBest` para qualquer outro nome ou número. "PersonalBest", "ClassBest" e "LastLap"
  abrem em "Sua melhor na sessão", como decidido; "SessionBest" continua. Teste `DeltaSettingsTests` (o perfil carrega
  inteiro, sem ".bad").
- **Tempo da referência** (`LapDeltaTracker.ReferenceTimes`, `DeltaReferenceTimes`): na linha, para cada variável com
  o `_OK` ligado a volta toda numa volta acompanhada desde a linha, `tempo da volta − delta` do último quadro antes
  dela. Na gravação: 101,096 / 101,070 / 101,053 / 101,058 no evento e 103,434 / 103,417 / 103,422 na sessão.
- **Antes da primeira volta conhecida** (proposta da implementação, confirmada pelo Guilherme em 2026-11-15):
  1. a melhor volta da sessão que o jogo publica (`LapBestLapTime`) é a referência da sessão; se for menor, a do
     evento; quando ela melhora depois da primeira leitura da sessão, também a última volta limpa;
  2. a do evento passa de uma sessão para a outra da mesma inscrição (`SubSessionId`). Na gravação, a corrida
     começou com 1:41,081 da classificação, e o delta do evento das voltas 1 a 3 (que o jogo já dava) passou a ter
     rótulo e volta prevista;
  3. uma volta acompanhada desde a linha, sem pit lane e sem nenhum quadro fora da pista, é tratada como limpa na
     linha: vira a última limpa e, se for mais rápida, a da sessão e a do evento. É o que o jogo passa a usar na volta
     seguinte; sem isso, o rótulo ficaria uma volta atrasado depois de cada volta limpa. Na linha seguinte, a
     implícita confirma ou corrige. Na gravação, a volta 3 deu 103,465 na linha e o jogo publicou 103,448 meio segundo
     depois.
  Não usamos o menor `BestLapSec` dos resultados das sessões: o `SessionInfo` não traz o tempo por piloto. O app
  acompanha o próprio `LapBestLapTime` sessão a sessão; aberto só na corrida, o evento fica "—" até a primeira volta
  limpa ou a primeira implícita.
- **O número aparece sem a referência:** o `DeltaPresenter` não zera mais o delta quando o tempo é nulo; "—" só no
  tempo e na volta prevista. Com "Sua melhor na sessão" (o padrão), o jogo só liga o delta depois da primeira volta
  limpa da sessão: nas voltas 1 a 3 desta corrida o número fica "—", como no painel do carro. Confirmado pelo
  Guilherme em 2026-11-15.
- **Setores** (pedido "confira o Setores"):
  - o overlay **Setores** não usa os deltas do jogo: mede os tempos por conta própria (`SectorTimesTracker`), com
    pit, fora da pista e pulo já invalidando. Nada mudou nele;
  - os **setores do Delta** (S1/S2/S3) usam. Agora um setor só tem valor se o delta da referência ficou ligado o setor
    inteiro: na volta 7, o S1 com o delta desligado e zerado sai "—", e S2 e S3 (+0,32 e +0,35 no evento) continuam
    medidos;
  - **bug achado na gravação:** no início da volta 6 o jogo deu `LapDistPct` −0,0000. O tracker tratava isso como fora
    da volta e perdia a volta inteira (setores "—" e a implícita da volta 7). Até −0,001 agora conta como a linha.
    Com isso, a volta 6 fecha −1,912 / −0,872 / −1,420 na sessão, que somam o −4,204 do jogo na linha. Teste
    `A_slightly_negative_position_after_the_line_is_the_line`, que falha sem a correção;
  - depois de um pulo, a medição recomeça na fronteira seguinte (antes, só na linha).

## Combustível
- **Voltas válidas** (`PlayerLapTracker`): o fora da pista é somado na volta (`OffTrackLimitSec` = 1 s; um intervalo
  entre quadros conta no máximo 0,5 s) e só mais de 1 s invalida. A amarela local (`Yellow`, `YellowWaving`) deixa de
  invalidar; o safety car (`Caution`, `CautionWaving`) continua, e a marca passou a se chamar `LapFlags.Caution`.
  A regra de ±25 % da mediana não mudou. Na gravação, as voltas 3 (amarela local) e 4 (0,8 s fora) passam a valer:
  média 2,858 a partir da volta 5, sem "estimado".
- **Voltas medidas** (`LapRecord.Measured`, `LapHistory.MeasuredAverageFuel`): sem parcial, reabastecimento, pit, 1ª
  volta e formação. São o primeiro degrau da estimativa. O `FuelHistory.FromLaps` continua só com as válidas: teste
  `Measured_laps_do_not_go_into_the_saved_consumption`.
- **Estimativa pela volta atual** (regra proposta pela implementação e confirmada pelo Guilherme em 2026-11-15, `FuelCalculator.LapEstimate` e `PlayerLapTracker.LapEstimate`):
  `(combustível no início − agora) / LapDistPct`, de 25 % a 99 % da volta, numa volta acompanhada desde a linha e sem
  pit, reabastecimento ou formação (a 1ª volta da corrida entra). Antes dos 25 %, ou numa volta que não serve, fica a
  última estimativa, que é a volta inteira anterior quando ela servia. O teto de 99 % evita a volta nova começar em
  99 % com quase nada gasto, se o contador virar um quadro antes da posição. A "média longa do L/h" não entrou: o L/h
  é o mesmo dado do combustível, só que instantâneo. O `FuelUsePerHour` continua no snapshot, mas fora do consumo. O
  valor é publicado sem alocar (`Interlocked` com os bits do `double`) e chega aos overlays por
  `ITelemetrySource.FuelPerLapEstimate`.
- **Ordem nova** (`FuelCalculator.Consumption`): válidas → medidas → salvo → volta atual; só a primeira sem "estimado".
- **Bug do Refuel:** compara com o menor combustível desde o início da volta. Teste `A_slow_refuel_is_caught` (subida
  de 0,05 L por quadro até +50 L): falha com a regra antiga e passa com a nova. Na gravação, a volta do pit passou a
  ter a marca `Refuel`.
- **Na gravação** (conferência fora da tela, com um programa no scratchpad que passa o `.pwrec` pelos trackers): o
  consumo mostrado teve no máximo 1 salto acima de 0,1 L ou para "—" por minuto, contra cerca de 39 antes. Antes da
  primeira volta medida, a estimativa ficou em 2,31 (a volta 1, interrompida pelo reboque aos 49 %) e depois em 2,50 e
  2,69 na volta 3; a volta inteira deu 2,785. Em Oulton, a primeira metade da volta gasta menos: aos 25–50 % a
  estimativa fica cerca de 5 % abaixo.

## Regra 6
- Teste novo de alocação nos dois trackers: quadros dentro de um setor (Delta) e dentro de uma volta (Combustível)
  alocam 0 bytes.
- **Achado:** o `RaceSnapshot.FindCar` (atrás do `PlayerCar`) usava `foreach` sobre `IReadOnlyList`, o que alocava um
  enumerador de 32 bytes a cada chamada. Já acontecia antes, em todo lugar que lê o `PlayerCar` por quadro. Agora é um
  laço com índice, com o mesmo resultado. O `SnapshotAllocationTests` continua passando.

## Textos e docs
- `.resx` nos três idiomas: `Dlt.Ref.EventBest` / `SessionBest` / `LastCleanLap` ("Sua melhor no evento", "Sua melhor
  na sessão", "Última volta limpa"; "Your event best", "Your session best", "Last clean lap"; "Tu mejor del evento",
  "Tu mejor de la sesión", "Última vuelta limpia"). Saíram `Dlt.Ref.PersonalBest`, `ClassBest` e `LastLap`. Também
  mudaram o exemplo do item "Nome da referência" e a descrição do Delta na lista de overlays (`Ovl.Desc.delta`), que
  citava a classe. Os textos em en e es foram confirmados pelo Guilherme em 2026-11-15.
- Prévia (`SampleRace.Delta`): o mockup (−0,342, 1:27,590, prevista 1:27,248) agora é o da referência padrão, a
  melhor na sessão; a do evento fica 0,18 s mais rápida e a última limpa 0,253 s mais lenta.
- `docs/04` §3 e §6, `docs/05` §5.1.1 e §5.12, `docs/06` (seção "Conferido no jogo (2026-11-14)"), `docs/decisoes.md`
  e `docs/roadmap.md` (L.1). Fora do pedido, mas para não contradizer o código: `docs/11`, na linha da classificação
  ("referência padrão: melhor pessoal") e na da largada (estimativa por `FuelUsePerHour`).

## Falta
- **Na tela** (sem "pode rodar" nesta branch): a tela de configurar o Delta com as três pílulas e o resumo do grupo;
  a prévia do Delta nos dois cenários; o Combustível com "estimado".
- **Na próxima corrida** (F1600): conferir o rótulo e a volta prevista nas três referências, o número nas primeiras
  voltas, os setores numa volta com saída de pista, a média do Combustível com escapadas curtas e a marca de
  reabastecimento no pit.
- A cena "Antes da largada" da prévia do Combustível: sem consumo salvo, a Média mostra "—", como na pista. O
  `FuelUseLitersPerHour` que a cena definia (e o teste que conferia) saiu na revisão, porque não serve mais a nada.

## Revisão
- O revisor achou textos com a regra antiga das voltas atípicas (amarela e qualquer saída de pista): o §5.1.8 do
  `docs/05`, o `docs/11` e, nos três `.resx`, `Fuel.Cfg.ignoreSlow.Desc` e `Fuel.Cfg.SavedNote`. Ficaram com "safety
  car" e "mais de 1 s fora da pista".
- O `DeltaReferenceJsonConverter` pula o valor inteiro quando o campo vem como objeto ou lista, senão o resto do perfil
  não seria lido. Os comentários do `PlayerLapTracker.LapEstimate` (a 1ª volta da corrida serve para estimar) e do
  `LapDeltaTracker.WatchSessionBest` (não confere se o carro está na pista) foram corrigidos, e a mesma frase no
  `docs/05` §5.12.
