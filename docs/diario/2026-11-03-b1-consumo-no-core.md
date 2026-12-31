# B1: consumo estimado e carro próximo no Core (2026-11-03)

Etapa `etapa/b1-consumo-no-core`, achado B1 (o crítico) da auditoria geral de 2026-11-02, decisão de 2026-11-02 em
`docs/decisoes.md`. Regra 1: as contas estavam nos ViewModels do Combustível e do Mapa, sem teste.

- **Docs primeiro:** `docs/05` §5.1.1 passa a dizer a ordem do tempo de volta de referência (média das 3 últimas
  voltas válidas → melhor → última → a do consumo salvo → a estimada do carro) e a do consumo sem voltas válidas
  (salvo, depois L/h × volta / 3600, os dois "estimado"), com os exemplos aprovados: 36 L/h e 100 s dão 1,00; salvo de
  2,80 vale 2,80; sem salvo e sem L/h, nada; com voltas, a média sem "estimado". O §5.15 ganhou a regra do carro
  próximo da opção "Perto de mim": distância pela pista com a virada da linha, até 8 % da volta com a borda incluída
  (o código pulava o carro só com `> 0,08`); não vale para o seu carro nem para os carros no pit.
- **Core:** `FuelCalculator.ReferenceLapTime` e `FuelCalculator.Consumption` (devolve um `FuelConsumption?`, um
  `record struct`: sem alocação a mais), e `Calc/MapProximity.cs` com `NearPct`, `Distance` e `IsNear`. O `IsNear` é
  escrito como "não passa do limite", igual ao filtro antigo, para um NaN continuar contando como próximo.
- **Overlays:** `FuelViewModel.BuildContext` e `TrackMapViewModel.Place` só chamam o Core. O comportamento não muda:
  mesma ordem, mesmo "estimado", o consumo salvo e o tempo dele só são lidos quando as fontes anteriores faltam, como
  antes.
- **Testes:** `FuelConsumptionTests` (10) e `MapProximityTests` (4) no `PitWall.Core.Tests`. `FuelPresenterTests` e
  `SampleRaceTests` sem mudança, verdes.
- **Pendência proposta (fora do escopo):** o `SessionViewModel` (linha 90) tem outro tempo de volta de referência
  (média → melhor → estimada, sem a última nem o salvo), também fora do Core. Proposta: um item próprio que o traga
  para o Core e decida se ele segue a mesma ordem do Combustível (`FuelCalculator.ReferenceLapTime`).
